using System.Text.Json;
using System.Text.Json.Serialization;
using CalmFilter;
using WindowRecorder;

namespace ControlCenter;

internal sealed record CorrectionSettings
{
    internal const int MinBrightness = 0;
    internal const int MaxBrightness = 255;
    internal const int MinMouseSensitivity = 10;
    internal const int MaxMouseSensitivity = 300;
    internal const int MinMouseSpeed = 50;
    internal const int MaxMouseSpeed = 20000;
    private const int FormatVersion = 1;
    private const double ReferenceMouseSpeed = 1000;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true
    };

    /// <summary>Values the Control Center starts with; "기본값으로" restores them.</summary>
    internal static CorrectionSettings Defaults { get; } = new()
    {
        BrightnessStrength = 55, DarkThreshold = 75, ColorModeIndex = 0, ShowReferencePoint = true,
        MouseMaximumSpeed = 5000, MouseSensitivity = 100, MouseSmoothing = 0
    };

    [JsonRequired]
    public int Version { get; init; } = FormatVersion;
    public required int BrightnessStrength { get; init; }
    public required int DarkThreshold { get; init; }
    public required int ColorModeIndex { get; init; }
    public required bool ShowReferencePoint { get; init; }
    public required int MouseMaximumSpeed { get; init; }
    public required int MouseSensitivity { get; init; }
    public required int MouseSmoothing { get; init; }

    internal CorrectionSettings FitTo(VideoAnalysis analysis) => FitTo([analysis]);

    internal CorrectionSettings FitTo(IReadOnlyCollection<VideoAnalysis> analyses)
    {
        var videoReports = analyses.Where(analysis => analysis.Samples.Count > 0).ToArray();
        var mouseReports = analyses.Where(analysis =>
            analysis.MouseSpeedSampleCount > 0 && analysis.AverageMouseSpeed > 0).ToArray();
        if (mouseReports.Select(analysis => analysis.MouseSpeedUnit).Distinct(StringComparer.OrdinalIgnoreCase).Count() > 1)
            throw new InvalidDataException("마우스 속도 단위가 같은 분석 결과를 선택하세요.");
        var fitted = this;
        if (videoReports.Length > 0)
        {
            fitted = fitted with
            {
                DarkThreshold = RoundWithin(videoReports.Average(report => report.AverageBrightness), MinBrightness, MaxBrightness),
                BrightnessStrength = RoundWithin(100 * Math.Sqrt(videoReports.Average(report => report.BrightnessVariance)) / (MaxBrightness / 2.0), 0, 100),
                ColorModeIndex = ColorFilterModes.GetRecommendedIndex(videoReports.Average(report => report.AverageRed), videoReports.Average(report => report.AverageGreen), videoReports.Average(report => report.AverageBlue))
            };
        }

        if (mouseReports.Length > 0)
        {
            double mean = mouseReports.Average(report => report.AverageMouseSpeed);
            double deviation = Math.Sqrt(mouseReports.Average(report => report.MouseSpeedVariance));
            int sensitivity = RoundWithin(100 * ReferenceMouseSpeed / mean, MinMouseSensitivity, MaxMouseSensitivity);
            fitted = fitted with
            {
                MouseSensitivity = sensitivity,
                MouseMaximumSpeed = RoundWithin((mean + 2 * deviation) * sensitivity / 100.0, MinMouseSpeed, MaxMouseSpeed)
            };
        }

        return fitted.Validate();
    }

    internal static CorrectionSettings Load(string path) => Parse(File.ReadAllBytes(path));

    internal void Save(string path)
    {
        path = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temporaryPath = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllBytes(temporaryPath, JsonSerializer.SerializeToUtf8Bytes(this, JsonOptions));
            File.Move(temporaryPath, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath)) File.Delete(temporaryPath);
        }
    }

    internal string ExportHex() => Convert.ToHexString(JsonSerializer.SerializeToUtf8Bytes(this));

    internal static CorrectionSettings ImportHex(string text) =>
        Parse(Convert.FromHexString(string.Concat(text.Where(character => !char.IsWhiteSpace(character)))));

    private static CorrectionSettings Parse(byte[] data)
    {
        ReadOnlySpan<byte> json = data;
        if (json.StartsWith(new byte[] { 0xEF, 0xBB, 0xBF })) json = json[3..];
        return (JsonSerializer.Deserialize<CorrectionSettings>(json, JsonOptions)
            ?? throw new InvalidDataException("보정 설정이 비어 있습니다.")).Validate();
    }

    private CorrectionSettings Validate()
    {
        if (Version != FormatVersion)
            throw new InvalidDataException($"지원하지 않는 보정 설정 버전입니다. ({Version})");
        if (BrightnessStrength is < 0 or > 100 || DarkThreshold is < MinBrightness or > MaxBrightness ||
            ColorModeIndex < 0 || ColorModeIndex >= ColorFilterModes.Names.Count ||
            MouseMaximumSpeed is < MinMouseSpeed or > MaxMouseSpeed ||
            MouseSensitivity is < MinMouseSensitivity or > MaxMouseSensitivity || MouseSmoothing is < 0 or > 100)
            throw new InvalidDataException("범위를 벗어난 보정 설정이 있습니다.");
        return this;
    }

    private static int RoundWithin(double value, int minimum, int maximum) =>
        (int)Math.Round(Math.Clamp(value, minimum, maximum), MidpointRounding.AwayFromZero);
}
