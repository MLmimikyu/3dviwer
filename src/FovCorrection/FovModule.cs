using ControlCenter.Modules;

namespace FovCorrection;

/// <summary>Fills the Control Center's "fov" slot with the dynamic field-of-view (vignette) correction.</summary>
public sealed class FovModule : IControlCenterModule, IControlCenterCorrectionModule, IControlCenterMetricsModule
{
    private readonly FovSettings settings = FovSettings.Load();
    private readonly FovEngine engine;

    // English for the Korean text this module shows. The Control Center switches its screens with these pairs.
    internal static readonly Dictionary<string, string> Translations = new(StringComparer.Ordinal)
    {
        ["시야각 보정"] = "FOV correction", ["동적 시야 제한"] = "Dynamic view limit", ["기본값으로"] = "Reset",
        ["최대 시야 축소"] = "Max restriction", ["최대 효과 속도"] = "Peak speed", ["기본 비네트"] = "Base vignette",
        ["이동 키 반영"] = "Movement keys", ["이동 키(WASD·방향키) 반영"] = "React to WASD and arrow keys",
        ["권장 게임 FOV"] = "Recommended game FOV", ["모니터(인치)"] = "Monitor (in)", ["거리(cm)"] = "Dist. (cm)",
        ["시야 제한 켜기"] = "Turn on view limit", ["시야 제한 끄기"] = "Turn off view limit", ["켜짐"] = "On", ["꺼짐"] = "Off",
        ["대상 창을 찾을 수 없습니다."] = "Target window not found.", ["오버레이를 그리지 못했습니다."] = "Could not draw the overlay.",
        ["마우스 움직임 감지를 시작하지 못했습니다."] = "Could not start mouse tracking."
    };

    public FovModule()
    {
        ControlCenterLanguage.AddTranslations(Translations);
        engine = new FovEngine(settings);
    }

    public string Id => "fov";

    public string DisplayName => ControlCenterLanguage.Text("시야각 보정");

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
