using System.Security.Cryptography;
using System.Text;

namespace WindowRecorder;

internal sealed class VideoAnalysisCache(string directory)
{
    // Bump when analysis changes in a way that invalidates earlier results.
    private const int AnalysisVersion = 1;

    internal static string DefaultDirectory => Path.Combine(VideoAnalysisFile.DefaultDirectory, "cache");

    internal async Task<(VideoAnalysis Analysis, bool CacheHit)> GetOrAnalyzeAsync(string path,
        Func<string, Task<(VideoAnalysis Analysis, bool CanCache)>> analyze, bool useCache = true)
    {
        string fullPath = Path.GetFullPath(path);
        CacheEntry? entry = useCache ? ReadEntry(fullPath) : null;
        if (entry is not null && TryLoad(entry) is VideoAnalysis cached && entry == ReadEntry(fullPath))
            return (cached, true);

        var (analysis, canCache) = await analyze(fullPath).ConfigureAwait(false);
        if (canCache && entry is not null && entry == ReadEntry(fullPath))
            TrySave(entry, analysis);
        return (analysis, false);
    }

    private CacheEntry? ReadEntry(string fullPath)
    {
        try
        {
            string? videoStamp = FileStamp(fullPath);
            if (videoStamp is null) return null;

            string pathId = Hash(fullPath);
            string key = Hash(FormattableString.Invariant($"{AnalysisVersion}\n{pathId}\n{videoStamp}\n") +
                string.Join('\n', FileStamp(RecordingSidecars.InputEventsPath(fullPath)),
                    FileStamp(RecordingSidecars.MouseSpeedPath(fullPath)), FileStamp(RecordingSidecars.MouseInputPath(fullPath))));
            return new CacheEntry(Path.Combine(directory, pathId + ".analysis.json"), key);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static string? FileStamp(string path)
    {
        var file = new FileInfo(path);
        try { return FormattableString.Invariant($"{file.Length}:{file.LastWriteTimeUtc.Ticks}:{file.CreationTimeUtc.Ticks}"); }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException) { return null; }
    }

    private static VideoAnalysis? TryLoad(CacheEntry entry)
    {
        try { return VideoAnalysisFile.LoadCached(entry.Path, entry.Key); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return null;
        }
    }

    private void TrySave(CacheEntry entry, VideoAnalysis analysis)
    {
        try
        {
            Directory.CreateDirectory(directory);
            VideoAnalysisFile.Save(entry.Path, analysis, entry.Key);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
        {
            // An unavailable cache must not prevent displaying a fresh analysis.
        }
    }

    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    private sealed record CacheEntry(string Path, string Key);
}
