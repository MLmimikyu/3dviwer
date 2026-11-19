using System.Text.Json;

namespace WindowRecorder;

internal readonly record struct MouseMovement(
    double TimeSeconds, long DeltaX, long DeltaY, double HorizontalDistance, double VerticalDistance, double Distance);

internal sealed record RecordingMouseInput(bool UsesRawMouseInput, MouseMovement[] MouseMoves)
{
    // Earlier readers require this array in directional input files.
    public object[] MovementIntervals => [];
}

internal static class RecordingSidecars
{
    private static readonly JsonSerializerOptions MouseSpeedOptions = new() { IncludeFields = true };
    private static readonly JsonSerializerOptions MouseInputOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    internal static string InputEventsPath(string videoPath) => videoPath + ".inputs.json";
    internal static string MouseSpeedPath(string videoPath) => videoPath + ".mouse-speed.json";
    internal static string MouseInputPath(string videoPath) => videoPath + ".look-input.json";

    internal static void WriteInputEvents(string videoPath, IReadOnlyList<double> inputEvents) =>
        File.WriteAllText(InputEventsPath(videoPath), JsonSerializer.Serialize(inputEvents));

    internal static void WriteMouseSpeeds(string videoPath, IReadOnlyList<(double Time, double Speed)> mouseSpeeds) =>
        File.WriteAllText(MouseSpeedPath(videoPath), JsonSerializer.Serialize(mouseSpeeds, MouseSpeedOptions));

    internal static void WriteMouseInput(string videoPath, RecordingMouseInput? input)
    {
        string destination = Path.GetFullPath(MouseInputPath(videoPath));
        string temporaryPath = Path.Combine(Path.GetDirectoryName(destination)!, $"{Guid.NewGuid():N}.tmp");
        try
        {
            using (var output = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                JsonSerializer.Serialize(output, input, MouseInputOptions);
            File.Move(temporaryPath, destination, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath)) File.Delete(temporaryPath);
        }
    }

    internal static double[]? ReadInputEvents(string sidecarPath) =>
        JsonSerializer.Deserialize<double[]>(File.ReadAllText(sidecarPath));

    internal static (double Time, double Speed)[]? ReadMouseSpeeds(string sidecarPath) =>
        JsonSerializer.Deserialize<(double Time, double Speed)[]>(File.ReadAllText(sidecarPath), MouseSpeedOptions);

    internal static RecordingMouseInput? ReadMouseInput(string sidecarPath)
    {
        using var file = new FileStream(sidecarPath, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        RecordingMouseInput? input = JsonSerializer.Deserialize<RecordingMouseInput>(file, MouseInputOptions);
        if (input is not { MouseMoves: not null }) return null;

        double previousTime = 0;
        foreach (MouseMovement move in input.MouseMoves)
        {
            if (!double.IsFinite(move.TimeSeconds) || move.TimeSeconds < previousTime ||
                !IsNonNegative(move.HorizontalDistance) || !IsNonNegative(move.VerticalDistance) ||
                !IsNonNegative(move.Distance))
                return null;
            previousTime = move.TimeSeconds;
        }

        return input;
    }

    private static bool IsNonNegative(double value) => double.IsFinite(value) && value >= 0;
}
