using System.Text.Json;
using System.Text.Json.Serialization;

namespace WindowRecorder;

internal static class RecordingSidecars
{
    private static readonly JsonSerializerOptions MouseSpeedOptions = new() { IncludeFields = true };

    internal static string InputEventsPath(string videoPath) => videoPath + ".inputs.json";
    internal static string MouseSpeedPath(string videoPath) => videoPath + ".mouse-speed.json";

    internal static void WriteInputEvents(string videoPath, IReadOnlyList<double> inputEvents) =>
        File.WriteAllText(InputEventsPath(videoPath), JsonSerializer.Serialize(inputEvents));

    internal static void WriteMouseSpeeds(string videoPath, IReadOnlyList<(double Time, double Speed)> mouseSpeeds,
        string unit, FovLookRecording? look = null) =>
        File.WriteAllText(MouseSpeedPath(videoPath), JsonSerializer.Serialize(new MouseSpeedRecording(unit, mouseSpeeds.ToArray(), look), MouseSpeedOptions));

    internal static double[]? ReadInputEvents(string sidecarPath) =>
        JsonSerializer.Deserialize<double[]>(File.ReadAllText(sidecarPath));

    internal static MouseSpeedRecording ReadMouseSpeedRecording(string sidecarPath)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(sidecarPath));
        var recording = document.RootElement.ValueKind == JsonValueKind.Array
            ? new MouseSpeedRecording("px/s", document.RootElement.Deserialize<(double Time, double Speed)[]>(MouseSpeedOptions) ?? [])
            : document.RootElement.Deserialize<MouseSpeedRecording>(MouseSpeedOptions);
        if (recording is null || recording.Samples is null || recording.Unit is not ("px/s" or "counts/s"))
            throw new JsonException("마우스 속도 기록의 형식이 올바르지 않습니다.");
        double previousTime = 0;
        foreach (var sample in recording.Samples)
        {
            if (!double.IsFinite(sample.Time) || sample.Time < previousTime ||
                !double.IsFinite(sample.Speed) || sample.Speed < 0)
                throw new JsonException("마우스 속도 기록의 값이 올바르지 않습니다.");
            previousTime = sample.Time;
        }
        // Legacy speed summaries and partially written look metadata still support risk analysis.
        return recording.Look is { } look && !IsValidLook(look) ? recording with { Look = null } : recording;
    }

    private static bool IsValidLook(FovLookRecording look)
    {
        if (look.Samples is null || look.Exclusions is null) return false;
        double lastEnd = 0;
        int lastSection = 0;
        foreach (FovLookSample sample in look.Samples)
        {
            if (!double.IsFinite(sample.Start) || !double.IsFinite(sample.End) ||
                sample.Start < lastEnd || sample.End < sample.Start ||
                sample.End - sample.Start > InputEventMonitor.MouseSampleSeconds + 0.001 ||
                !double.IsFinite(sample.Horizontal) || sample.Horizontal < 0 ||
                !double.IsFinite(sample.Vertical) || sample.Vertical < 0 ||
                !double.IsFinite(sample.DeltaX) || Math.Abs(sample.DeltaX) > sample.Horizontal ||
                sample.Section < lastSection)
                return false;
            lastEnd = sample.End;
            lastSection = sample.Section;
        }

        double previous = 0;
        foreach (double time in look.Exclusions)
        {
            if (!double.IsFinite(time) || time < previous) return false;
            previous = time;
        }
        return true;
    }

    internal sealed record MouseSpeedRecording(string Unit, (double Time, double Speed)[] Samples,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] FovLookRecording? Look = null);
}

internal sealed record FovLookRecording(FovLookSample[] Samples, double[] Exclusions);
internal readonly record struct FovLookSample(double Start, double End, double Horizontal, double Vertical,
    double DeltaX, bool MovementHeld, int Section);
