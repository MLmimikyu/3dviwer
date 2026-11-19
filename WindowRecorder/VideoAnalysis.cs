namespace WindowRecorder;

public sealed record AnalysisSample(
    double TimeSeconds,
    double Risk,
    double Movement,
    double Rotation,
    double Shake,
    double BrightnessChange,
    double VisualDifference,
    double Brightness = 0,
    double Blue = 0,
    double Green = 0,
    double Red = 0,
    double? MouseSpeed = null,
    double? InputLagMilliseconds = null,
    double? ScreenLagMilliseconds = null,
    double RepeatedMotionScore = 0);

public sealed record RiskSegment(double StartSeconds, double EndSeconds, double PeakRisk);

public sealed record LookSegment(double StartSeconds, double EndSeconds, string Direction, string? ClipPath);

public sealed record VideoAnalysis(
    string FilePath,
    double DurationSeconds,
    IReadOnlyList<AnalysisSample> Samples,
    IReadOnlyList<RiskSegment> RiskSegments)
{
    public IReadOnlyList<LookSegment> LookSegments { get; init; } = Array.Empty<LookSegment>();
    public string? LookClipExportError { get; init; }
    public double? FovDegrees { get; init; }
    public string? FovClassification { get; init; }
    public string MouseSpeedUnit { get; init; } = "px/s";

    public double AverageBrightness => Mean(Samples.Select(x => x.Brightness));
    public double BrightnessVariance => Variance(Samples.Select(x => x.Brightness));
    public double AverageBlue => Mean(Samples.Select(x => x.Blue));
    public double BlueVariance => Variance(Samples.Select(x => x.Blue));
    public double AverageGreen => Mean(Samples.Select(x => x.Green));
    public double GreenVariance => Variance(Samples.Select(x => x.Green));
    public double AverageRed => Mean(Samples.Select(x => x.Red));
    public double RedVariance => Variance(Samples.Select(x => x.Red));
    public double AverageMouseSpeed => Mean(Samples.Where(x => x.MouseSpeed.HasValue).Select(x => x.MouseSpeed!.Value));
    public double MouseSpeedVariance => Variance(Samples.Where(x => x.MouseSpeed.HasValue).Select(x => x.MouseSpeed!.Value));
    public int MouseSpeedSampleCount => Samples.Count(x => x.MouseSpeed.HasValue);

    private static double Mean(IEnumerable<double> values) { var a = values.ToArray(); return a.Length == 0 ? 0 : a.Average(); }
    private static double Variance(IEnumerable<double> values) { var a = values.ToArray(); if (a.Length == 0) return 0; double m = a.Average(); return a.Average(x => (x - m) * (x - m)); }
    public double AverageRisk => Samples.Count == 0 ? 0 : Samples.Average(x => x.Risk);
    public double PeakRisk => Samples.Count == 0 ? 0 : Samples.Max(x => x.Risk);
    public double? EstimatedInputLag => Samples.Where(x => x.InputLagMilliseconds.HasValue)
        .Select(x => x.InputLagMilliseconds!.Value).DefaultIfEmpty(double.NaN)
        .Average() is var value && double.IsFinite(value) ? value : null;
    public double? PeakScreenLag => Samples.Where(x => x.ScreenLagMilliseconds.HasValue)
        .Select(x => x.ScreenLagMilliseconds!.Value).DefaultIfEmpty(double.NaN)
        .Max() is var value && double.IsFinite(value) ? value : null;
}
