using System.Text.Json;

namespace MotionSickness.Privacy;

/// <summary>
/// FR-27 Local Data Storage: profiles, test results, mouse speed logs and
/// recordings are stored only on this computer, under
/// %LOCALAPPDATA%\MotionSicknessDetector. Nothing is sent over a network.
///
/// Layout:
///   index.json                         profiles, consents, test results, recording list, activity log
///   recordings\{id}.mp4                recordings (auto-deleted after the retention period)
///   mouse\{profileId}\{sessionId}.csv  mouse speed logs (time, speed px/s, dx, dy)
///
/// index.json is guarded by a named mutex, so several apps of the project
/// (WindowRecorder, CalmFilter, ...) can use the same store at the same time.
/// Only built-in .NET libraries are used.
/// </summary>
public sealed class LocalDataStore : IDisposable
{
    private const int MaxAuditEntries = 1000;
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private readonly Mutex fileMutex;
    private readonly object localLock = new();

    public LocalDataStore(string? dataDir = null)
    {
        DataDir = dataDir ?? DefaultDataDir();
        RecordingsDir = Path.Combine(DataDir, "recordings");
        MouseLogsDir = Path.Combine(DataDir, "mouse");
        IndexPath = Path.Combine(DataDir, "index.json");
        Directory.CreateDirectory(RecordingsDir);
        Directory.CreateDirectory(MouseLogsDir);

        // One mutex name per data folder, shared by every process using it.
        string key = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(Path.GetFullPath(DataDir).ToUpperInvariant())))[..16];
        fileMutex = new Mutex(false, $@"Local\MotionSicknessDetector.{key}");
    }

    public string DataDir { get; }
    public string RecordingsDir { get; }
    public string MouseLogsDir { get; }
    public string IndexPath { get; }

    public static string DefaultDataDir() => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MotionSicknessDetector");

    // ---- Index access (cross-process safe) ---------------------------------

    internal T Read<T>(Func<StoreIndex, T> read) => WithLock(() => read(Load()));

    internal T Update<T>(Func<StoreIndex, T> change) => WithLock(() =>
    {
        StoreIndex index = Load();
        T result = change(index);
        Save(index);
        return result;
    });

    internal void Update(Action<StoreIndex> change) => Update(index => { change(index); return true; });

    private T WithLock<T>(Func<T> action)
    {
        lock (localLock)
        {
            bool owned = false;
            try
            {
                try { owned = fileMutex.WaitOne(TimeSpan.FromSeconds(10)); }
                catch (AbandonedMutexException) { owned = true; } // the other app crashed; we own it now
                if (!owned) throw new IOException("Local data store is busy. Try again.");
                return action();
            }
            finally
            {
                if (owned) fileMutex.ReleaseMutex();
            }
        }
    }

    private StoreIndex Load()
    {
        if (!File.Exists(IndexPath)) return new StoreIndex();
        try
        {
            return JsonSerializer.Deserialize<StoreIndex>(File.ReadAllText(IndexPath), JsonOptions) ?? new StoreIndex();
        }
        catch (JsonException)
        {
            // Keep the damaged file for inspection instead of crashing the app.
            File.Move(IndexPath, IndexPath + $".corrupt-{DateTime.UtcNow:yyyyMMddHHmmss}", overwrite: true);
            return new StoreIndex();
        }
    }

    private void Save(StoreIndex index)
    {
        if (index.AuditLog.Count > MaxAuditEntries)
            index.AuditLog.RemoveRange(0, index.AuditLog.Count - MaxAuditEntries);
        string temp = IndexPath + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(index, JsonOptions));
        File.Move(temp, IndexPath, overwrite: true); // atomic replace: never a half-written index
    }

    internal static void Audit(StoreIndex index, string action, string? profileId, string detail = "") =>
        index.AuditLog.Add(new AuditEntry { Action = action, ProfileId = profileId, Detail = detail });

    // ---- Profiles ----------------------------------------------------------

    public Profile CreateProfile(string name, int retentionDays = PrivacyManager.DefaultRetentionDays)
    {
        PrivacyManager.ValidateRetention(retentionDays);
        var profile = new Profile { Name = name, RetentionDays = retentionDays };
        Update(index =>
        {
            index.Profiles.Add(profile);
            Audit(index, "create_profile", profile.Id, name);
        });
        return profile;
    }

    /// <summary>Returns the first profile, creating one if none exist yet.</summary>
    public Profile GetOrCreateDefaultProfile(string name) => Update(index =>
    {
        Profile? existing = index.Profiles.FirstOrDefault();
        if (existing is not null) return existing;
        var profile = new Profile { Name = name };
        index.Profiles.Add(profile);
        Audit(index, "create_profile", profile.Id, name);
        return profile;
    });

    public Profile GetProfile(string profileId) => Read(index => RequireProfile(index, profileId));

    internal static Profile RequireProfile(StoreIndex index, string profileId) =>
        index.Profiles.FirstOrDefault(profile => profile.Id == profileId)
        ?? throw new KeyNotFoundException($"Unknown profile {profileId}");

    public IReadOnlyList<Profile> ListProfiles() => Read(index => index.Profiles.ToList());

    // ---- Test results ------------------------------------------------------

    public TestResult AddTestResult(string profileId, string testType, double? score,
        IDictionary<string, double>? details = null, string? recordingId = null)
    {
        var result = new TestResult
        {
            ProfileId = profileId,
            TestType = testType,
            Score = score,
            RecordingId = recordingId,
            Details = details is null ? new() : new Dictionary<string, double>(details)
        };
        Update(index =>
        {
            if (index.Profiles.All(p => p.Id != profileId))
                throw new KeyNotFoundException($"Unknown profile {profileId}");
            index.TestResults.Add(result);
        });
        return result;
    }

    public IReadOnlyList<TestResult> ListTestResults(string profileId) =>
        Read(index => index.TestResults.Where(t => t.ProfileId == profileId).OrderBy(t => t.CreatedAt).ToList());

    // ---- Mouse speed logs (written by MouseSpeedLogger) --------------------

    public string GetMouseLogPath(string profileId, string sessionId)
    {
        string dir = Path.Combine(MouseLogsDir, SafeName(profileId));
        Directory.CreateDirectory(dir);
        return Path.Combine(dir, SafeName(sessionId) + ".csv");
    }

    public IReadOnlyList<MouseLogSession> ListMouseLogs(string profileId)
    {
        string dir = Path.Combine(MouseLogsDir, SafeName(profileId));
        if (!Directory.Exists(dir)) return Array.Empty<MouseLogSession>();
        return new DirectoryInfo(dir).GetFiles("*.csv")
            .OrderBy(f => f.LastWriteTimeUtc)
            .Select(f => new MouseLogSession
            {
                ProfileId = profileId,
                SessionId = Path.GetFileNameWithoutExtension(f.Name),
                FilePath = f.FullName,
                LastWrite = f.LastWriteTimeUtc,
                SizeBytes = f.Length
            })
            .ToList();
    }

    // ---- Recordings (saving goes through PrivacyManager to enforce consent) -

    public IReadOnlyList<RecordingInfo> ListRecordings(string? profileId = null) => Read(index =>
        index.Recordings.Where(r => profileId is null || r.ProfileId == profileId)
            .OrderBy(r => r.CreatedAt).ToList());

    public string GetRecordingPath(RecordingInfo recording) => Path.Combine(RecordingsDir, recording.FileName);

    private static string SafeName(string value)
    {
        char[] invalid = Path.GetInvalidFileNameChars();
        string cleaned = new(value.Select(c => invalid.Contains(c) || c == '.' ? '_' : c).ToArray());
        return cleaned.Length == 0 ? "_" : cleaned;
    }

    public void Dispose() => fileMutex.Dispose();
}
