namespace CalmFilter;

internal sealed record CalmSettings(
    int FilterStrength,
    int DarkSceneThreshold,
    bool ShowReferencePoint,
    string ColorMode,
    int ReferenceSize,
    string ReferenceColor);
