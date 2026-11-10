namespace CalmFilter;

internal sealed record WindowItem(IntPtr Handle, string Title)
{
    public override string ToString() => Title;
}

internal sealed record CalmSettings(
    int FilterStrength,
    int DarkSceneThreshold,
    bool ShowReferencePoint,
    string ColorMode,
    int ReferenceSize,
    string ReferenceColor);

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
