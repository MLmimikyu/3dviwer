using System.Text.Json;

namespace MotionSickness.Privacy;

/// <summary>A recording that has started but is not stored yet (no expiry until it completes).</summary>
public sealed class PendingRecording
{
    internal PendingRecording(string id, string profileId, string filePath)
    {
        Id = id;
        ProfileId = profileId;
        FilePath = filePath;
    }

    public string Id { get; }
    public string ProfileId { get; }
    /// <summary>Write the recording to this path (e.g. pass it to the screen recorder).</summary>
    public string FilePath { get; }
    public DateTimeOffset StartedAt { get; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// FR-28 Consent and Data Control:
///  * asks for explicit consent before recording and refuses to record without it;
///  * lets the user view and delete all stored data;
///  * deletes recordings automatically after the retention period the user chose
///    (default 7 days).
/// </summary>
public sealed class PrivacyManager : IDisposable
{
    public const int DefaultRetentionDays = 7;
    public const int MinRetentionDays = 1;
    public const int MaxRetentionDays = 365;
    public const string ConsentRecording = "recording";

    private static readonly TimeSpan OrphanAge = TimeSpan.FromHours(1);
    private static readonly JsonSerializerOptions ExportOptions = new() { WriteIndented = true };

    private readonly LocalDataStore store;
    private readonly Func<string, bool> consentPrompt;
    private readonly Dictionary<string, PendingRecording> pending = new();
    private readonly object pendingLock = new();
    private System.Threading.Timer? purgeTimer;

    /// <param name="consentPrompt">
    /// Shows the consent text to the user and returns true only on an explicit "yes".
    /// </param>
    public PrivacyManager(LocalDataStore store, Func<string, bool> consentPrompt)
    {
        this.store = store;
        this.consentPrompt = consentPrompt;
        RemoveOrphanedFiles();      // leftovers from a crash during recording
        PurgeExpiredRecordings();   // clean up on start-up
    }

    public LocalDataStore Store => store;

    public static void ValidateRetention(int days)
    {
        if (days < MinRetentionDays || days > MaxRetentionDays)
            throw new ArgumentOutOfRangeException(nameof(days),
                $"보관 기간은 {MinRetentionDays}~{MaxRetentionDays}일 사이여야 합니다.");
    }

    public static string BuildConsentText(int retentionDays) =>
        "3D 멀미 분석을 위해 선택한 게임 창을 녹화하고, 키보드·마우스 입력 시각과 마우스 속도를 기록합니다.\n\n" +
        "• 녹화와 기록은 이 컴퓨터에만 저장되며 외부로 전송되지 않습니다.\n" +
        $"• 녹화 파일은 {retentionDays}일 후 자동으로 삭제됩니다. (보관 기간은 '내 데이터 관리'에서 변경)\n" +
        "• 저장된 데이터는 언제든지 확인하고 삭제할 수 있으며, 동의도 철회할 수 있습니다.\n\n" +
        "녹화에 동의하십니까?";

    // ---- Consent -----------------------------------------------------------

    public bool HasConsent(string profileId, string consentType = ConsentRecording) =>
        store.Read(index => index.Consents.Any(c => c.ProfileId == profileId && c.ConsentType == consentType && c.Granted));

    /// <summary>Asks the user. Consent is never assumed: anything but an explicit yes is a no.</summary>
    public bool RequestRecordingConsent(string profileId)
    {
        int days = store.GetProfile(profileId).RetentionDays;
        bool granted = consentPrompt(BuildConsentText(days));
        SetConsent(profileId, ConsentRecording, granted);
        return granted;
    }

    /// <summary>Withdraws recording consent. Returns the number of recordings deleted.</summary>
    public int WithdrawConsent(string profileId, bool deleteExisting = true)
    {
        SetConsent(profileId, ConsentRecording, false);
        return deleteExisting ? DeleteRecordingsForProfile(profileId) : 0;
    }

    public void EnsureRecordingAllowed(string profileId)
    {
        if (!HasConsent(profileId) && !RequestRecordingConsent(profileId))
            throw new ConsentRequiredException("녹화 동의가 없어 녹화할 수 없습니다.");
    }

    private void SetConsent(string profileId, string consentType, bool granted) => store.Update(index =>
    {
        ConsentRecord? record = index.Consents.FirstOrDefault(c => c.ProfileId == profileId && c.ConsentType == consentType);
        if (record is null)
        {
            record = new ConsentRecord { ProfileId = profileId, ConsentType = consentType };
            index.Consents.Add(record);
        }
        record.Granted = granted;
        record.UpdatedAt = DateTimeOffset.UtcNow;
        LocalDataStore.Audit(index, granted ? "consent_granted" : "consent_declined_or_withdrawn", profileId, consentType);
    });

    // ---- Recordings --------------------------------------------------------

    /// <summary>
    /// Checks consent (asking if needed) and returns the path to record into.
    /// Ask before gameplay where possible: the prompt waits for the user.
    /// </summary>
    public PendingRecording BeginRecording(string profileId, string extension = "mp4")
    {
        EnsureRecordingAllowed(profileId);
        string id = Guid.NewGuid().ToString();
        string ext = extension.TrimStart('.');
        if (ext.Length == 0) ext = "bin";
        var recording = new PendingRecording(id, profileId, Path.Combine(store.RecordingsDir, $"{id}.{ext}"));
        lock (pendingLock) pending[id] = recording;
        return recording;
    }

    /// <summary>Stores a finished recording and schedules its automatic deletion.</summary>
    public RecordingInfo CompleteRecording(PendingRecording recording)
    {
        lock (pendingLock) pending.Remove(recording.Id);
        if (!File.Exists(recording.FilePath))
            throw new FileNotFoundException("녹화 파일을 찾을 수 없습니다.", recording.FilePath);

        return store.Update(index =>
        {
            Profile profile = index.Profiles.FirstOrDefault(p => p.Id == recording.ProfileId)
                ?? throw new KeyNotFoundException($"Unknown profile {recording.ProfileId}");
            var info = new RecordingInfo
            {
                Id = recording.Id,
                ProfileId = recording.ProfileId,
                FileName = Path.GetFileName(recording.FilePath),
                CreatedAt = recording.StartedAt,
                ExpiresAt = recording.StartedAt.AddDays(profile.RetentionDays),
                SizeBytes = new FileInfo(recording.FilePath).Length
            };
            index.Recordings.Add(info);
            LocalDataStore.Audit(index, "save_recording", recording.ProfileId, info.Id);
            return info;
        });
    }

    /// <summary>Discards a recording that failed or was cancelled.</summary>
    public void CancelRecording(PendingRecording recording)
    {
        lock (pendingLock) pending.Remove(recording.Id);
        DeleteRecordingFiles(recording.Id);
    }

    // ---- Retention ---------------------------------------------------------

    /// <summary>
    /// Changes the retention period. Existing recordings are rescheduled from
    /// their creation time, and anything now overdue is deleted at once.
    /// </summary>
    public void SetRetentionDays(string profileId, int days)
    {
        ValidateRetention(days);
        store.Update(index =>
        {
            Profile profile = index.Profiles.FirstOrDefault(p => p.Id == profileId)
                ?? throw new KeyNotFoundException($"Unknown profile {profileId}");
            profile.RetentionDays = days;
            foreach (RecordingInfo r in index.Recordings.Where(x => x.ProfileId == profileId))
                r.ExpiresAt = r.CreatedAt.AddDays(days);
            LocalDataStore.Audit(index, "set_retention", profileId, days.ToString());
        });
        PurgeExpiredRecordings();
    }

    public int PurgeExpiredRecordings(DateTimeOffset? now = null)
    {
        DateTimeOffset cutoff = now ?? DateTimeOffset.UtcNow;
        List<string> expired = store.Read(index =>
            index.Recordings.Where(r => r.ExpiresAt <= cutoff).Select(r => r.Id).ToList());
        foreach (string id in expired) DeleteRecording(id, "retention_expired");
        return expired.Count;
    }

    /// <summary>Runs the retention clean-up in the background (default: every hour).</summary>
    public void StartAutoPurge(TimeSpan? interval = null)
    {
        TimeSpan period = interval ?? TimeSpan.FromHours(1);
        StopAutoPurge();
        purgeTimer = new System.Threading.Timer(_ =>
        {
            try { PurgeExpiredRecordings(); }
            catch { /* try again next time; never crash the app from a timer */ }
        }, null, period, period);
    }

    public void StopAutoPurge()
    {
        purgeTimer?.Dispose();
        purgeTimer = null;
    }

    private void RemoveOrphanedFiles()
    {
        HashSet<string> known = store.Read(index => index.Recordings.Select(r => r.Id).ToHashSet());
        DateTime oldEnough = DateTime.UtcNow - OrphanAge; // skip files another app may still be writing
        foreach (FileInfo file in new DirectoryInfo(store.RecordingsDir).GetFiles())
        {
            string id = file.Name.Split('.')[0];
            bool active;
            lock (pendingLock) active = pending.ContainsKey(id);
            if (!known.Contains(id) && !active && file.LastWriteTimeUtc < oldEnough)
                TryDelete(file.FullName);
        }
    }

    // ---- View all data -----------------------------------------------------

    public StoredDataView ViewAllData(string profileId)
    {
        StoredDataView view = store.Read(index =>
        {
            Profile profile = index.Profiles.FirstOrDefault(p => p.Id == profileId)
                ?? throw new KeyNotFoundException($"Unknown profile {profileId}");
            return new StoredDataView
            {
                StorageLocation = store.DataDir,
                Profile = profile,
                Consents = index.Consents.Where(c => c.ProfileId == profileId).ToList(),
                TestResults = index.TestResults.Where(t => t.ProfileId == profileId).OrderBy(t => t.CreatedAt).ToList(),
                Recordings = index.Recordings.Where(r => r.ProfileId == profileId).OrderBy(r => r.CreatedAt).ToList(),
                ActivityLog = index.AuditLog.Where(a => a.ProfileId == profileId).ToList()
            };
        });
        view.MouseLogs = store.ListMouseLogs(profileId).ToList();
        return view;
    }

    /// <summary>Writes everything stored about the profile to a readable JSON file.</summary>
    public string ExportAllData(string profileId, string destinationPath)
    {
        File.WriteAllText(destinationPath, JsonSerializer.Serialize(ViewAllData(profileId), ExportOptions));
        return destinationPath;
    }

    // ---- Deletion ----------------------------------------------------------

    public bool DeleteRecording(string recordingId, string reason = "user_request")
    {
        bool removed = store.Update(index =>
        {
            RecordingInfo? rec = index.Recordings.FirstOrDefault(r => r.Id == recordingId);
            if (rec is null) return false;
            index.Recordings.Remove(rec);
            foreach (TestResult t in index.TestResults.Where(x => x.RecordingId == recordingId))
                t.RecordingId = null;
            LocalDataStore.Audit(index, "delete_recording", rec.ProfileId, $"{recordingId} ({reason})");
            return true;
        });
        if (removed) DeleteRecordingFiles(recordingId);
        return removed;
    }

    public int DeleteRecordingsForProfile(string profileId)
    {
        IReadOnlyList<RecordingInfo> recordings = store.ListRecordings(profileId);
        foreach (RecordingInfo r in recordings) DeleteRecording(r.Id);
        return recordings.Count;
    }

    public bool DeleteTestResult(string resultId) => store.Update(index =>
    {
        TestResult? result = index.TestResults.FirstOrDefault(t => t.Id == resultId);
        if (result is null) return false;
        index.TestResults.Remove(result);
        LocalDataStore.Audit(index, "delete_test_result", result.ProfileId, resultId);
        return true;
    });

    public int DeleteMouseLogs(string profileId, string? sessionId = null)
    {
        int count = 0;
        foreach (MouseLogSession log in store.ListMouseLogs(profileId))
        {
            if (sessionId is not null && log.SessionId != sessionId) continue;
            if (TryDelete(log.FilePath)) count++;
        }
        store.Update(index => LocalDataStore.Audit(index, "delete_mouse_logs", profileId, sessionId ?? "all"));
        return count;
    }

    /// <summary>Deletes the profile and everything linked to it.</summary>
    public void DeleteProfile(string profileId)
    {
        DeleteRecordingsForProfile(profileId);
        DeleteMouseLogs(profileId);
        TryDeleteDirectory(Path.Combine(store.MouseLogsDir, profileId));
        store.Update(index =>
        {
            index.Profiles.RemoveAll(p => p.Id == profileId);
            index.Consents.RemoveAll(c => c.ProfileId == profileId);
            index.TestResults.RemoveAll(t => t.ProfileId == profileId);
            index.AuditLog.RemoveAll(a => a.ProfileId == profileId);
        });
    }

    /// <summary>Wipes every profile, result, log and recording on this computer.</summary>
    public void DeleteAllData()
    {
        lock (pendingLock) pending.Clear();
        store.Update(index =>
        {
            index.Profiles.Clear();
            index.Consents.Clear();
            index.TestResults.Clear();
            index.Recordings.Clear();
            index.AuditLog.Clear();
        });
        foreach (string file in Directory.GetFiles(store.RecordingsDir)) TryDelete(file);
        foreach (string dir in Directory.GetDirectories(store.MouseLogsDir)) TryDeleteDirectory(dir);
        foreach (string file in Directory.GetFiles(store.DataDir, "index.json.corrupt-*")) TryDelete(file);
    }

    private void DeleteRecordingFiles(string recordingId)
    {
        // The video and any side files such as "{id}.mp4.inputs.json".
        foreach (string file in Directory.GetFiles(store.RecordingsDir, recordingId + ".*"))
            TryDelete(file);
    }

    private static bool TryDelete(string path)
    {
        try
        {
            if (!File.Exists(path)) return false;
            File.Delete(path);
            return true;
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    private static void TryDeleteDirectory(string path)
    {
        try { if (Directory.Exists(path)) Directory.Delete(path, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    public void Dispose() => StopAutoPurge();
}
