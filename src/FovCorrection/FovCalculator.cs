namespace FovCorrection;

/// <summary>Viewing-angle calculations for a display and viewing distance.</summary>
internal static class FovCalculator
{
    private const double CmPerInch = 2.54;

    /// <summary>Horizontal range commonly advised for first-person games to reduce motion sickness.</summary>
    public const double RecommendedHorizontalMin = 90;
    public const double RecommendedHorizontalMax = 110;

    /// <summary>Angle the screen actually occupies in the player's view.</summary>
    public static (double Horizontal, double Vertical) PhysicalAngles(double diagonalInches, double aspect, double distanceCm)
    {
        double diagonalCm = diagonalInches * CmPerInch;
        double heightCm = diagonalCm / Math.Sqrt(1 + aspect * aspect);
        double widthCm = heightCm * aspect;
        return (ToDegrees(2 * Math.Atan(widthCm / (2 * distanceCm))), ToDegrees(2 * Math.Atan(heightCm / (2 * distanceCm))));
    }

    /// <summary>Converts a horizontal FOV to the vertical FOV some games ask for instead.</summary>
    public static double HorizontalToVertical(double horizontalDegrees, double aspect) =>
        ToDegrees(2 * Math.Atan(Math.Tan(ToRadians(horizontalDegrees) / 2) / aspect));

    private static double ToDegrees(double radians) => radians * 180 / Math.PI;

    private static double ToRadians(double degrees) => degrees * Math.PI / 180;
}
