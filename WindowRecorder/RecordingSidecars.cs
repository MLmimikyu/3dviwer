using System.Text.Json;

namespace WindowRecorder;

internal readonly record struct MouseMovement(
    double TimeSeconds, long DeltaX, long DeltaY, double HorizontalDistance, double VerticalDistance, double Distance);

internal readonly record struct MovementInterval(double StartSeconds, double EndSeconds);

internal sealed record RecordingLookInput(
    bool UsesRawMouseInput, MouseMovement[] MouseMoves, MovementInterval[] MovementIntervals);

internal static class RecordingSidecars
{
    private static readonly JsonSerializerOptions MouseSpeedOptions = new() { IncludeFields = true };
    private static readonly JsonSerializerOptions LookInputOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    internal static string InputEventsPath(string videoPath) => videoPath + ".inputs.json";
    internal static string MouseSpeedPath(string videoPath) => videoPath + ".mouse-speed.json";
    internal static string LookInputPath(string videoPath) => videoPath + ".look-input.json";

    internal static void WriteInputEvents(string videoPath, IReadOnlyList<double> inputEvents) =>
        File.WriteAllText(InputEventsPath(videoPath), JsonSerializer.Serialize(inputEvents));

    internal static void WriteMouseSpeeds(string videoPath, IReadOnlyList<(double Time, double Speed)> mouseSpeeds) =>
        File.WriteAllText(MouseSpeedPath(videoPath), JsonSerializer.Serialize(mouseSpeeds, MouseSpeedOptions));

    internal static void WriteLookInput(string videoPath, RecordingLookInput? input)
    {
        string destination = Path.GetFullPath(LookInputPath(videoPath));
        string temporaryPath = Path.Combine(Path.GetDirectoryName(destination)!, $"{Guid.NewGuid():N}.tmp");
        try
        {
            using (var output = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                JsonSerializer.Serialize(output, input, LookInputOptions);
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

    internal static RecordingLookInput? ReadLookInput(string sidecarPath)
    {
        using var file = new FileStream(sidecarPath, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        RecordingLookInput? input = JsonSerializer.Deserialize<RecordingLookInput>(file, LookInputOptions);
        if (input is not { MouseMoves: not null, MovementIntervals: not null }) return null;

        double previousTime = 0;
        foreach (MouseMovement move in input.MouseMoves)
        {
            if (!double.IsFinite(move.TimeSeconds) || move.TimeSeconds < previousTime ||
                !IsNonNegative(move.HorizontalDistance) || !IsNonNegative(move.VerticalDistance) ||
                !IsNonNegative(move.Distance))
                return null;
            previousTime = move.TimeSeconds;
        }

        previousTime = 0;
        foreach (MovementInterval interval in input.MovementIntervals)
        {
            if (!double.IsFinite(interval.StartSeconds) || !double.IsFinite(interval.EndSeconds) ||
                interval.StartSeconds < previousTime || interval.EndSeconds < interval.StartSeconds)
                return null;
            previousTime = interval.EndSeconds;
        }
        return input;
    }

    private static bool IsNonNegative(double value) => double.IsFinite(value) && value >= 0;
}
