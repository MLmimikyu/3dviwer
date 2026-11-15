namespace ControlCenter.Modules;

/// <summary>A separately built ControlCenter plugin that supplies a tool view.</summary>
public interface IControlCenterModule
{
    string Id { get; }
    string DisplayName { get; }
    Control CreateView(ControlCenterModuleContext context);
}

/// <summary>Shared state passed to optional modules.</summary>
public sealed record ControlCenterModuleContext(IntPtr? TargetWindowHandle);
