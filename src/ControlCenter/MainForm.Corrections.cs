namespace ControlCenter;

public sealed partial class MainForm
{
    private readonly BuiltInCorrection colorCorrection;
    private readonly BuiltInCorrection mouseCorrection;
    private readonly BuiltInCorrection fovCorrection;

    private IEnumerable<BuiltInCorrection> Corrections
    {
        get
        {
            yield return colorCorrection;
            yield return mouseCorrection;
            yield return fovCorrection;
        }
    }

    private sealed class BuiltInCorrection(Func<bool> isEnabled, Action<bool> setEnabled)
    {
        public bool IsEnabled => isEnabled();

        public void SetEnabled(bool enabled) => setEnabled(enabled);
    }
}
