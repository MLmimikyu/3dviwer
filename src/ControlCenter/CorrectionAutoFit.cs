using CalmFilter;
using WindowRecorder;

namespace ControlCenter;

/// <summary>Calculates bounded settings from per-report distributions so long recordings do not dominate a fit.</summary>
internal sealed record CorrectionAutoFit(
    int? BrightnessStrength,
    int? DarkThreshold,
    int? ColorModeIndex,
    int? MouseSensitivity,
    int? MouseMaximumSpeed,
    int? FovZoom)
{
    private const double LumaScale = 255;
    private const double ReferenceMouseSpeed = 1000;
    private const int MinimumActiveMouseSamples = 5;
    private const int MinimumAutoFitMouseLimit = 900;
    private const double MinimumFovConfidence = 0.55;

    internal bool HasVideo => BrightnessStrength.HasValue || ColorModeIndex.HasValue;
    internal bool HasMouse => MouseSensitivity.HasValue;
    internal bool HasSettings => HasVideo || HasMouse || FovZoom.HasValue;

    internal CorrectionSettings ApplyTo(CorrectionSettings current) => current with
    {
        BrightnessStrength = BrightnessStrength ?? current.BrightnessStrength,
        DarkThreshold = DarkThreshold ?? current.DarkThreshold,
        ColorModeIndex = ColorModeIndex ?? current.ColorModeIndex,
        MouseSensitivity = MouseSensitivity ?? current.MouseSensitivity,
        MouseMaximumSpeed = MouseMaximumSpeed ?? current.MouseMaximumSpeed,
        FovZoom = FovZoom ?? current.FovZoom
    };

    internal static CorrectionAutoFit Calculate(IReadOnlyCollection<VideoAnalysis> reports)
    {
        var brightness = new List<(double Threshold, double Strength)>();
        var colors = new List<(double Red, double Green, double Blue)>();
        var mouse = new List<(string Unit, double Typical, double Upper, double FastRisk)>();
        double fovSum = 0;
        double fovWeight = 0;
        int fovReports = 0;
        foreach (var report in reports)
        {
            var samples = report.Samples;
            double[] luma = Sorted(samples.Select(s => s.Brightness)
                .Where(IsChannel).Select(value => value / LumaScale));
            if (luma.Length > 0)
            {
                double median = Quantile(luma, 0.50);
                double low = Quantile(luma, 0.10);
                double high = Quantile(luma, 0.90);
                double darkness = Unit((0.42 - median) / 0.32);
                double glare = Unit((high - 0.68) / 0.30);
                double spread = Unit((high - low - 0.08) / 0.50);
                double risk = Quantile(Sorted(samples.Select(s => Unit(s.Risk / 100))), 0.80);
                double threshold = 0.70 * median + 0.30 * Quantile(luma, 0.30) + 0.08 * darkness;
                double strength = 0.16 + 0.46 * spread + 0.16 * darkness + 0.12 * glare + 0.10 * risk;
                brightness.Add((threshold, strength));
            }

            var chroma = samples.Where(s => IsChannel(s.Red) && IsChannel(s.Green) && IsChannel(s.Blue))
                .Select(s => (s.Red, s.Green, s.Blue, Total: s.Red + s.Green + s.Blue))
                .Where(s => s.Total >= 60).ToArray();
            if (chroma.Length > 0)
            {
                colors.Add((
                    Quantile(Sorted(chroma.Select(s => s.Red / s.Total)), 0.50),
                    Quantile(Sorted(chroma.Select(s => s.Green / s.Total)), 0.50),
                    Quantile(Sorted(chroma.Select(s => s.Blue / s.Total)), 0.50)));
            }

            var activeMouse = samples.Where(s => s.MouseSpeed is double speed && double.IsFinite(speed) && speed >= 1).ToArray();
            if (activeMouse.Length >= MinimumActiveMouseSamples)
            {
                if (!string.Equals(report.MouseSpeedUnit, "counts/s", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(report.MouseSpeedUnit, "px/s", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("지원하지 않는 마우스 속도 단위입니다.");

                double[] speeds = Sorted(activeMouse.Select(s => s.MouseSpeed!.Value));
                double typical = Quantile(speeds, 0.60);
                double upper = Math.Min(Quantile(speeds, 0.95), typical * 4);
                double fastThreshold = Quantile(speeds, 0.80);
                double[] fastRisks = Sorted(activeMouse.Where(s => s.MouseSpeed!.Value >= fastThreshold)
                    .Select(s => Unit(s.Risk / 100)));
                mouse.Add((report.MouseSpeedUnit, typical, upper, Quantile(fastRisks, 0.50)));
            }

            double confidence = ReliableFovConfidence(report);
            if (confidence > 0)
            {
                fovSum += report.Fov.Score!.Value * confidence;
                fovWeight += confidence;
                fovReports++;
            }
        }

        int? darkThreshold = null;
        int? brightnessStrength = null;
        if (brightness.Count > 0)
        {
            darkThreshold = RoundWithin(brightness.Average(r => r.Threshold) * LumaScale, 40, 200);
            brightnessStrength = RoundWithin(brightness.Average(r => r.Strength) * 100, 15, 85);
        }

        int? colorMode = null;
        if (colors.Count > 0)
            colorMode = ColorFilterModes.GetRecommendedIndex(
                Quantile(Sorted(colors.Select(r => r.Red)), 0.50) * LumaScale,
                Quantile(Sorted(colors.Select(r => r.Green)), 0.50) * LumaScale,
                Quantile(Sorted(colors.Select(r => r.Blue)), 0.50) * LumaScale);

        int? sensitivity = null;
        int? mouseMaximum = null;
        if (mouse.Count > 0)
        {
            if (mouse.Select(r => r.Unit).Distinct(StringComparer.OrdinalIgnoreCase).Count() > 1)
                throw new InvalidDataException("마우스 속도 단위가 같은 분석 결과를 선택하세요.");

            double typical = Quantile(Sorted(mouse.Select(r => r.Typical)), 0.50);
            double upper = Quantile(Sorted(mouse.Select(r => r.Upper)), 0.50);
            double fastRisk = mouse.Average(r => r.FastRisk);
            // Square-root scaling moderates large differences in input speed. Very fast risky motion gets less gain.
            sensitivity = RoundWithin(100 * Math.Sqrt(ReferenceMouseSpeed / typical) * (1 - 0.12 * fastRisk), 65, 150);
            mouseMaximum = RoundWithin(upper * (1.10 - 0.15 * fastRisk) * sensitivity.Value / 100,
                MinimumAutoFitMouseLimit, CorrectionSettings.MaxMouseSpeed);
        }

        int? fieldOfView = null;
        if (fovReports > 0)
        {
            double degrees = fovSum / fovWeight;
            double amount = Unit((degrees - 80) / 40);
            fieldOfView = FovCorrection.FovView.ZoomFromLegacyStrength(
                RoundWithin(65 * amount * (0.65 + 0.35 * fovWeight / fovReports), 0, 65));
        }

        return new CorrectionAutoFit(brightnessStrength, darkThreshold, colorMode, sensitivity, mouseMaximum, fieldOfView);
    }

    internal static double ReliableFovConfidence(VideoAnalysis report) =>
        report.Fov is { ModelVersion: FovPrediction.LocalModelVersion or FovPrediction.VideoModelVersion or FovPrediction.GpModelVersion,
            Score: >= 35 and <= 150,
            Confidence: >= MinimumFovConfidence and <= 1 } prediction &&
            (prediction.ModelVersion != FovPrediction.GpModelVersion || prediction.UncertaintyDegrees is >= 0 and <= 5)
            ? prediction.Confidence!.Value : 0;

    private static bool IsChannel(double value) => value is >= 0 and <= LumaScale;

    private static double Unit(double value) => double.IsFinite(value) ? Math.Clamp(value, 0, 1) : 0;

    private static double[] Sorted(IEnumerable<double> values) => values.Order().ToArray();

    private static double Quantile(double[] sorted, double percentile)
    {
        double index = (sorted.Length - 1) * percentile;
        int lower = (int)index;
        double start = sorted[lower];
        return start + (sorted[(int)Math.Ceiling(index)] - start) * (index - lower);
    }

    private static int RoundWithin(double value, int minimum, int maximum) =>
        (int)Math.Round(Math.Clamp(value, minimum, maximum), MidpointRounding.AwayFromZero);
}
