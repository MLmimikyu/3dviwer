using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ControlCenter;

/// <summary>
/// One line of a history file: a setting the user changed ("setting"), a new level the correction settled at
/// ("applied") or a correction switched on or off ("toggle"). <see cref="Time"/> is the first moment of the change.
/// </summary>
internal sealed record HistoryEntry
{
    public required DateTimeOffset Time { get; init; }
    public required string Type { get; init; }
    public required string Key { get; init; }
    public required string Label { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public double? Value { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public double? Previous { get; init; }
    /// <summary>Unit of a numeric value, for example "px/s" or "%". Null for named choices such as a colour mode.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Unit { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Text { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? PreviousText { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public bool? On { get; init; }
    /// <summary>For a correction switched on: every setting of that correction at that moment, by key.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public Dictionary<string, double>? Values { get; init; }
}

/// <summary>
/// Stores the correction history as one JSON Lines file per local day. Only changes are written, so the files
/// stay small and each line can be read on its own.
/// </summary>
internal sealed class CorrectionHistory
{
    private const string FilePrefix = "history-";
    // Keep Korean labels readable when someone opens the files directly.
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    private readonly string directory;

    public CorrectionHistory(string directory) => this.directory = directory;

    public string Directory => directory;

    /// <summary>Set when the last write failed; the history is a convenience and never blocks the corrections.</summary>
    public string? LastError { get; private set; }

    public void Append(HistoryEntry entry)
    {
        try
        {
            System.IO.Directory.CreateDirectory(directory);
            File.AppendAllLines(PathFor(entry.Time.LocalDateTime.Date), [JsonSerializer.Serialize(entry, JsonOptions)]);
            LastError = null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            LastError = ControlCenter.Modules.ControlCenterLanguage.Pick("기록을 저장하지 못했습니다: ", "Could not save history: ") + exception.Message;
        }
    }

    /// <summary>The newest entries across all days, newest first.</summary>
    public List<HistoryEntry> LoadRecent(int limit)
    {
        var result = new List<HistoryEntry>();
        foreach (DateTime day in Days().OrderByDescending(day => day))
        {
            string[] lines;
            try { lines = File.ReadAllLines(PathFor(day)); }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { continue; }
            var entries = new List<HistoryEntry>();
            foreach (string line in lines)
            {
                try
                {
                    if (JsonSerializer.Deserialize<HistoryEntry>(line, JsonOptions) is { } entry) entries.Add(entry);
                }
                catch (JsonException)
                {
                    // Skip a damaged line (for example from an older format) and keep the rest of the day.
                }
            }
            // Applied levels are written once they have held for a moment, so lines can arrive slightly out of order.
            result.AddRange(entries.OrderByDescending(entry => entry.Time));
            if (result.Count >= limit) break;
        }
        return result.Take(limit).ToList();
    }

    /// <summary>Deletes every history file. Returns how many day files were removed.</summary>
    public int Clear()
    {
        int removed = 0;
        foreach (DateTime day in Days())
        {
            File.Delete(PathFor(day));
            removed++;
        }
        return removed;
    }

    private IEnumerable<DateTime> Days()
    {
        if (!System.IO.Directory.Exists(directory)) return [];
        return System.IO.Directory.EnumerateFiles(directory, FilePrefix + "*.jsonl")
            .Select(path => Path.GetFileNameWithoutExtension(path)[FilePrefix.Length..])
            .Select(name => DateTime.TryParseExact(name, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : (DateTime?)null)
            .Where(day => day is not null)
            .Select(day => day!.Value)
            .ToArray();
    }

    private string PathFor(DateTime day) => Path.Combine(directory, $"{FilePrefix}{day:yyyy-MM-dd}.jsonl");
}
