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

/// <summary>The provider supplies the label. Score uses the provider's documented scale.</summary>
public sealed record FovPrediction(string Label, double? Score = null, string? ModelVersion = null)
{
    internal void Validate()
    {
        if (!FovLabels.All.Contains(Label) || (Score is double score && !double.IsFinite(score)))
            throw new InvalidDataException("FOV 라벨 또는 점수가 올바르지 않습니다.");
    }
}

/// <summary>
/// Implement with the external local-model pipeline, including stationary look-around
/// segment extraction and low-resolution conversion. Return null when no usable segment exists.
/// The host has no default provider and does not run inference until one is connected.
/// </summary>
public interface IFovAnalysisProvider
{
    Task<FovPrediction?> AnalyzeAsync(string videoPath, CancellationToken cancellationToken = default);
}
