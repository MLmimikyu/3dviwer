using ControlCenter.Modules;

namespace FovCorrection;

/// <summary>Fills the Control Center's "fov" slot with the dynamic field-of-view (vignette) correction.</summary>
public sealed class FovModule : IControlCenterModule, IControlCenterCorrectionModule, IControlCenterMetricsModule
{
    private readonly FovSettings settings = FovSettings.Load();
    private readonly FovEngine engine;

    public FovModule() => engine = new FovEngine(settings);

    public string Id => "fov";

    public string DisplayName => "시야각 보정";

    public bool IsEnabled => engine.IsEnabled;

    public void SetEnabled(bool enabled) => engine.SetEnabled(enabled);

    public Control CreateView(ControlCenterModuleContext context)
    {
        // The view is rebuilt whenever the target window changes; the engine and its state live here.
        engine.SetTarget(context.TargetWindowHandle ?? IntPtr.Zero);
        return new FovView(engine, settings, context.TargetWindowHandle);
    }

    public IReadOnlyList<ControlCenterMetric> GetSettingMetrics() =>
    [
        new("fov.max", "최대 시야 축소", settings.MaxRestrictionPercent, "%"),
        new("fov.speed", "최대 효과 속도", settings.FullEffectSpeed, "px/s"),
        new("fov.base", "기본 비네트", settings.BaseRestrictionPercent, "%"),
        new("fov.keys", "이동 키 반영", settings.ReactToMovementKeys ? 1 : 0, "", settings.ReactToMovementKeys ? "켜짐" : "꺼짐")
    ];
}
