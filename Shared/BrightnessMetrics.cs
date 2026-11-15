namespace MotionSickness.Common;

/// <summary>
/// Shared brightness definition for capture and video analysis:
/// Rec. 601 luma on gamma-encoded 8-bit RGB, with a 5% trim at both ends.
/// The result remains on the familiar 0-255 scale.
/// </summary>
public static class BrightnessMetrics
{
    public const double TrimFraction = 0.05;

    public static double Luminance(byte red, byte green, byte blue) =>
        red * 0.299 + green * 0.587 + blue * 0.114;

    public static double TrimmedMean(IEnumerable<double> luminances)
    {
        double[] values = luminances.OrderBy(value => value).ToArray();
        if (values.Length == 0) return 0;
        int trim = (int)(values.Length * TrimFraction);
        int count = values.Length - trim * 2;
        double sum = 0;
        for (int i = trim; i < trim + count; i++) sum += values[i];
        return sum / count;
    }
}
