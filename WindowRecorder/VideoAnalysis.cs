namespace WindowRecorder;

internal sealed record AnalysisSample(
    double TimeSeconds,
    double Risk,
    double Movement,
    double Rotation,
    double Shake,
    double BrightnessChange,
    double VisualDifference,
    double? InputLagMilliseconds = null,
    double? ScreenLagMilliseconds = null,
    double RepeatedMotionScore = 0);

internal sealed record RiskSegment(double StartSeconds, double EndSeconds, double PeakRisk);

internal sealed record VideoAnalysis(
    string FilePath,
    double DurationSeconds,
    IReadOnlyList<AnalysisSample> Samples,
    IReadOnlyList<RiskSegment> RiskSegments)
{
    public double AverageRisk => Samples.Count == 0 ? 0 : Samples.Average(x => x.Risk);
    public double PeakRisk => Samples.Count == 0 ? 0 : Samples.Max(x => x.Risk);
    public double? EstimatedInputLag => Samples.Where(x => x.InputLagMilliseconds.HasValue)
        .Select(x => x.InputLagMilliseconds!.Value).DefaultIfEmpty(double.NaN)
        .Average() is var value && double.IsFinite(value) ? value : null;
    public double? PeakScreenLag => Samples.Where(x => x.ScreenLagMilliseconds.HasValue)
        .Select(x => x.ScreenLagMilliseconds!.Value).DefaultIfEmpty(double.NaN)
        .Max() is var value && double.IsFinite(value) ? value : null;
}
