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

internal sealed record SceneColorInfo(double Brightness, double Red, double Green, double Blue, bool CaptureSucceeded)
{
    public double BlueBias => Blue - (Red + Green) / 2.0;
}
