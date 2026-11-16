using System.Text.Json;

namespace WindowRecorder;

internal static class RecordingSidecars
{
    private static readonly JsonSerializerOptions MouseSpeedOptions = new() { IncludeFields = true };

    internal static string InputEventsPath(string videoPath) => videoPath + ".inputs.json";
    internal static string MouseSpeedPath(string videoPath) => videoPath + ".mouse-speed.json";

    internal static void WriteInputEvents(string videoPath, IReadOnlyList<double> inputEvents) =>
        File.WriteAllText(InputEventsPath(videoPath), JsonSerializer.Serialize(inputEvents));

    internal static void WriteMouseSpeeds(string videoPath, IReadOnlyList<(double Time, double Speed)> mouseSpeeds) =>
        File.WriteAllText(MouseSpeedPath(videoPath), JsonSerializer.Serialize(mouseSpeeds, MouseSpeedOptions));

    internal static double[]? ReadInputEvents(string sidecarPath) =>
        JsonSerializer.Deserialize<double[]>(File.ReadAllText(sidecarPath));

    internal static (double Time, double Speed)[]? ReadMouseSpeeds(string sidecarPath) =>
        JsonSerializer.Deserialize<(double Time, double Speed)[]>(File.ReadAllText(sidecarPath), MouseSpeedOptions);
}
