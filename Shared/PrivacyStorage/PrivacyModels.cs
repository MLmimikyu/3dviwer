namespace MotionSickness.Privacy;

// Data kept on the user's computer (FR-27). All times are UTC.

public sealed class Profile
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Name { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public int RetentionDays { get; set; } = PrivacyManager.DefaultRetentionDays;
}

public sealed class ConsentRecord
{
    public string ProfileId { get; set; } = "";
    public string ConsentType { get; set; } = PrivacyManager.ConsentRecording;
    public bool Granted { get; set; }
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class TestResult
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string ProfileId { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public string TestType { get; set; } = "";
    public double? Score { get; set; }
    /// <summary>Recording this result belongs to, if it was made from a stored recording.</summary>
    public string? RecordingId { get; set; }
    /// <summary>Extra numbers for the test (e.g. average risk, input lag).</summary>
    public Dictionary<string, double> Details { get; set; } = new();
}

public sealed class RecordingInfo
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string ProfileId { get; set; } = "";
    public string FileName { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset ExpiresAt { get; set; }
    public long SizeBytes { get; set; }
}

public sealed class MouseLogSession
{
    public string ProfileId { get; set; } = "";
    public string SessionId { get; set; } = "";
    public string FilePath { get; set; } = "";
    public DateTimeOffset LastWrite { get; set; }
    public long SizeBytes { get; set; }
}

public sealed class AuditEntry
{
    public DateTimeOffset Time { get; set; } = DateTimeOffset.UtcNow;
    public string? ProfileId { get; set; }
    public string Action { get; set; } = "";
    public string Detail { get; set; } = "";
}

/// <summary>Contents of index.json.</summary>
public sealed class StoreIndex
{
    public int Version { get; set; } = 1;
    public List<Profile> Profiles { get; set; } = new();
    public List<ConsentRecord> Consents { get; set; } = new();
    public List<TestResult> TestResults { get; set; } = new();
    public List<RecordingInfo> Recordings { get; set; } = new();
    public List<AuditEntry> AuditLog { get; set; } = new();
}

/// <summary>Everything stored about one profile (FR-28 "view all data").</summary>
public sealed class StoredDataView
{
    public string StorageLocation { get; set; } = "";
    public Profile Profile { get; set; } = new();
    public List<ConsentRecord> Consents { get; set; } = new();
    public List<TestResult> TestResults { get; set; } = new();
    public List<MouseLogSession> MouseLogs { get; set; } = new();
    public List<RecordingInfo> Recordings { get; set; } = new();
    public List<AuditEntry> ActivityLog { get; set; } = new();
}

public sealed class ConsentRequiredException : InvalidOperationException
{
    public ConsentRequiredException(string message) : base(message) { }
}
