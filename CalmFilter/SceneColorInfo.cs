namespace CalmFilter;

internal sealed record SceneColorInfo(
    double Brightness,
    double Red,
    double Green,
    double Blue,
    double ShadowRatio,
    double HighlightRatio,
    double Saturation,
    Color DominantColor,
    double Confidence,
    bool CaptureSucceeded)
{
    public double BlueBias => Blue - Red;
    public double WarmBias => Red - Blue;
}
