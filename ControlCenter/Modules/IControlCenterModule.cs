namespace ControlCenter.Modules;

/// <summary>A separately built ControlCenter plugin that supplies a tool view.</summary>
public interface IControlCenterModule
{
    string Id { get; }
    string DisplayName { get; }
    Control CreateView(ControlCenterModuleContext context);
}

/// <summary>Optional contract for modules controlled by the shared corrections switch.</summary>
public interface IControlCenterCorrectionModule
{
    bool IsEnabled { get; }
    void SetEnabled(bool enabled);
}

/// <summary>Shared state passed to optional modules.</summary>
public sealed record ControlCenterModuleContext(IntPtr? TargetWindowHandle);
