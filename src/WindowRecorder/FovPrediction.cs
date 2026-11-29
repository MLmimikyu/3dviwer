using System.Text.Json.Serialization;

namespace WindowRecorder;

public static class FovLabels
{
    public const string VeryNarrow = "매우 좁음";
    public const string Narrow = "좁음";
    public const string Normal = "보통";
    public const string Wide = "넓음";
    public const string VeryWide = "매우 넓음";

    public static IReadOnlyList<string> All { get; } =
        Array.AsReadOnly(new[] { VeryNarrow, Narrow, Normal, Wide, VeryWide });
}

/// <summary>FOV values read from an analysis report. The local model scores in horizontal degrees.</summary>
public sealed record FovPrediction(string Label, double? Score = null, string? ModelVersion = null)
{
    public const string LocalModelVersion = "horizontal-yaw-v1";
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? Confidence { get; init; }
    public static FovPrediction Default { get; } = new(FovLabels.Normal, 0);

    internal static string LabelForHorizontalDegrees(double degrees) => degrees switch
    {
        < 65 => FovLabels.VeryNarrow,
        < 80 => FovLabels.Narrow,
        < 100 => FovLabels.Normal,
        < 115 => FovLabels.Wide,
        _ => FovLabels.VeryWide
    };

    internal void Validate()
    {
        if (!FovLabels.All.Contains(Label) || (Score is double score && !double.IsFinite(score)) ||
            (Confidence is double confidence && !(confidence >= 0 && confidence <= 1)))
            throw new InvalidDataException("FOV 라벨 또는 점수가 올바르지 않습니다.");
    }
}
