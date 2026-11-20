namespace CalmFilter;

internal enum ColorFilterMode
{
    Automatic,
    LiftShadows,
    ReduceBlueLight,
    FixedWarm,
    ReduceGlare,
    BalanceRed,
    BalanceGreen,
    BalanceMagenta,
    NeutralGray
}

public static class ColorFilterModes
{
    // Keep the original indices and labels for existing settings.
    public static IReadOnlyList<string> Names { get; } = Array.AsReadOnly(new[]
    {
        "자동 균형",
        "어두운 장면 밝힘",
        "블루라이트 감소",
        "따뜻한 색상 고정",
        "밝은 장면 눈부심 완화",
        "붉은색 편향 완화",
        "녹색 편향 완화",
        "보라색 편향 완화",
        "중립 회색"
    });

    public static int GetRecommendedIndex(double red, double green, double blue) =>
        (int)Recommend(red, green, blue);

    internal static ColorFilterMode Recommend(double red, double green, double blue)
    {
        const double minimumBias = 18;
        if (Math.Min(red, blue) - green >= minimumBias) return ColorFilterMode.BalanceMagenta;
        if (blue - Math.Max(red, green) >= minimumBias) return ColorFilterMode.ReduceBlueLight;
        if (red - Math.Max(green, blue) >= minimumBias) return ColorFilterMode.BalanceRed;
        if (green - Math.Max(red, blue) >= minimumBias) return ColorFilterMode.BalanceGreen;
        return ColorFilterMode.Automatic;
    }
}
