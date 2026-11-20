using System.Text.Json;

namespace WindowRecorder;

internal static class RecordingSidecars
{
    private static readonly JsonSerializerOptions MouseSpeedOptions = new() { IncludeFields = true };

    internal static string InputEventsPath(string videoPath) => videoPath + ".inputs.json";
    internal static string MouseSpeedPath(string videoPath) => videoPath + ".mouse-speed.json";

    internal static void WriteInputEvents(string videoPath, IReadOnlyList<double> inputEvents) =>
        File.WriteAllText(InputEventsPath(videoPath), JsonSerializer.Serialize(inputEvents));

    internal static void WriteMouseSpeeds(string videoPath, IReadOnlyList<(double Time, double Speed)> mouseSpeeds, string unit) =>
        File.WriteAllText(MouseSpeedPath(videoPath), JsonSerializer.Serialize(new MouseSpeedRecording(unit, mouseSpeeds.ToArray()), MouseSpeedOptions));

    internal static double[]? ReadInputEvents(string sidecarPath) =>
        JsonSerializer.Deserialize<double[]>(File.ReadAllText(sidecarPath));

    internal static (double Time, double Speed)[]? ReadMouseSpeeds(string sidecarPath) =>
        ReadMouseSpeedRecording(sidecarPath).Samples;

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
        return recording;
    }

    internal sealed record MouseSpeedRecording(string Unit, (double Time, double Speed)[] Samples);

}
