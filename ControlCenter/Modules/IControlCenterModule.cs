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

/// <summary>Optional contract for a FOV module that consumes local model results.</summary>
public interface IControlCenterFovSettings
{
    void ApplyFovSettings(IntPtr windowHandle, double? horizontalDegrees, string? classification);
}

/// <summary>State for the currently selected top-level window, passed to a module view.</summary>
public sealed record ControlCenterModuleContext(IntPtr? TargetWindowHandle);
