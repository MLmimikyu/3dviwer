namespace ControlCenter;

internal sealed record DeveloperSample(DateTime Time, bool ColorEnabled, bool MouseEnabled, string Correction);
internal sealed record DeveloperEvent(DateTime Time, string Message);

internal sealed class DeveloperTelemetry
{
    private static readonly TimeSpan Retention = TimeSpan.FromMinutes(30);
    private readonly List<DeveloperSample> samples = new();
    private readonly List<DeveloperEvent> events = new();
    private bool? lastColorEnabled;
    private bool? lastMouseEnabled;
    private string? lastCorrection;

    internal void Capture(bool colorEnabled, bool mouseEnabled, string correction)
    {
        DateTime now = DateTime.Now;
        samples.Add(new DeveloperSample(now, colorEnabled, mouseEnabled, correction));
        if (lastColorEnabled != colorEnabled) AddEvent(now, $"색상 보정 {(colorEnabled ? "시작" : "종료")}");
        if (lastMouseEnabled != mouseEnabled) AddEvent(now, $"마우스 보정 {(mouseEnabled ? "시작" : "종료")}");
        if (colorEnabled && lastCorrection is not null && lastCorrection != correction)
            AddEvent(now, $"화면 보정 변경: {correction}");
        lastColorEnabled = colorEnabled;
        lastMouseEnabled = mouseEnabled;
        lastCorrection = correction;
        Trim(now);
    }

    internal void AddEvent(string message) => AddEvent(DateTime.Now, message);
    internal DeveloperSample[] GetSamples() => samples.ToArray();
    internal DeveloperEvent[] GetEvents() => events.ToArray();

    private void AddEvent(DateTime time, string message)
    {
        events.Add(new DeveloperEvent(time, message));
        Trim(time);
    }

    private void Trim(DateTime now)
    {
        DateTime cutoff = now - Retention;
        samples.RemoveAll(sample => sample.Time < cutoff);
        events.RemoveAll(item => item.Time < cutoff);
    }
}
