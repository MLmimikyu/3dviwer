using System.Collections.Concurrent;
using System.Globalization;
using System.Text;

namespace MotionSickness.Privacy;

/// <summary>
/// Real-time mouse speed logging for a running game (FR-27).
///
/// <see cref="Record"/> only adds the sample to an in-memory queue, so it is
/// safe to call from a low-level mouse hook or the game loop at 1000 Hz. A
/// background thread appends queued samples to a CSV file in batches
/// (default every 0.5 s), so the hook never waits for the disk.
/// </summary>
public sealed class MouseSpeedLogger : IDisposable
{
    private readonly ConcurrentQueue<(DateTimeOffset Time, double Speed, double Dx, double Dy)> queue = new();
    private readonly ManualResetEventSlim stopSignal = new(false);
    private readonly TimeSpan flushInterval;
    private readonly Thread worker;
    private readonly object flushLock = new();
    private bool started;
    private bool stopped;

    public MouseSpeedLogger(LocalDataStore store, string profileId, string? sessionId = null, TimeSpan? flushInterval = null)
    {
        SessionId = sessionId ?? $"{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid().ToString()[..8]}";
        FilePath = store.GetMouseLogPath(profileId, SessionId);
        this.flushInterval = flushInterval ?? TimeSpan.FromMilliseconds(500);
        worker = new Thread(Run) { IsBackground = true, Name = "MouseSpeedLogger" };
    }

    public string SessionId { get; }
    public string FilePath { get; }
    public long SamplesWritten { get; private set; }
    public long SamplesDropped { get; private set; }

    public MouseSpeedLogger Start()
    {
        if (!started)
        {
            started = true;
            worker.Start();
        }
        return this;
    }

    /// <summary>Call for every mouse move. Never touches the disk.</summary>
    public void Record(double speedPxPerSecond, double dx, double dy) =>
        queue.Enqueue((DateTimeOffset.UtcNow, speedPxPerSecond, dx, dy));

    /// <summary>Convenience: speed in px/s from a raw movement and the time it took.</summary>
    public void RecordDelta(double dx, double dy, double elapsedSeconds) =>
        Record(elapsedSeconds > 0 ? Math.Sqrt(dx * dx + dy * dy) / elapsedSeconds : 0, dx, dy);

    /// <summary>Writes everything queued so far. Returns the number of samples written.</summary>
    public int Flush()
    {
        lock (flushLock)
        {
            if (queue.IsEmpty) return 0;
            var text = new StringBuilder();
            int count = 0;
            while (queue.TryDequeue(out var s))
            {
                text.Append(s.Time.ToString("O", CultureInfo.InvariantCulture)).Append(',')
                    .Append(s.Speed.ToString("0.###", CultureInfo.InvariantCulture)).Append(',')
                    .Append(s.Dx.ToString(CultureInfo.InvariantCulture)).Append(',')
                    .Append(s.Dy.ToString(CultureInfo.InvariantCulture)).Append('\n');
                count++;
            }
            try
            {
                bool isNew = !File.Exists(FilePath);
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                // Open per batch with sharing, so the user can view or delete the file at any time.
                using var stream = new FileStream(FilePath, FileMode.Append, FileAccess.Write,
                    FileShare.ReadWrite | FileShare.Delete);
                using var writer = new StreamWriter(stream, new UTF8Encoding(false));
                if (isNew) writer.Write("utc_time,speed_px_per_s,dx,dy\n");
                writer.Write(text.ToString());
                SamplesWritten += count;
                return count;
            }
            catch (IOException) { SamplesDropped += count; return 0; }
            catch (UnauthorizedAccessException) { SamplesDropped += count; return 0; }
        }
    }

    private void Run()
    {
        while (!stopSignal.Wait(flushInterval)) Flush();
        Flush();
    }

    /// <summary>Stops the background writer and saves everything still queued.</summary>
    public void Stop()
    {
        if (stopped) return;
        stopped = true;
        stopSignal.Set();
        if (started) worker.Join();
        else Flush();
    }

    public void Dispose()
    {
        Stop();
        stopSignal.Dispose();
    }
}
