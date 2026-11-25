namespace ControlCenter.Modules;

/// <summary>
/// Contract for a separately developed feature module. Build it as a DLL and
/// place it in the application's Modules folder to fill the matching UI slot.
/// </summary>
public interface IControlCenterModule
{
    string Id { get; }
    string DisplayName { get; }
    Control CreateView(ControlCenterModuleContext context);
}

/// <summary>Optional contract for modules controlled by the shared correction toggle.</summary>
public interface IControlCenterCorrectionModule
{
    bool IsEnabled { get; }
    void SetEnabled(bool enabled);
}

/// <summary>
/// Optional contract for modules whose settings are written to the correction history when the user changes them.
/// Keys must be stable across versions, because saved history refers to them.
/// </summary>
public interface IControlCenterMetricsModule
{
    /// <summary>Current values of the settings the user adjusts. Polled several times a second.</summary>
    IReadOnlyList<ControlCenterMetric> GetSettingMetrics();
}

/// <summary>
/// One setting value. <paramref name="Key"/> is "category.name", for example "fov.max".
/// <paramref name="Text"/> names a choice (such as a colour mode) instead of showing the number.
/// </summary>
public sealed record ControlCenterMetric(string Key, string Label, double Value, string Unit, string? Text = null);

/// <summary>State for the currently selected top-level window, passed to a module view.</summary>
public sealed record ControlCenterModuleContext(IntPtr? TargetWindowHandle);
