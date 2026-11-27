using System.Reflection;
using System.Runtime.Loader;
using ControlCenter.Modules;
using MotionSickness.Common;

namespace ControlCenter;

public sealed partial class MainForm
{
    private readonly Dictionary<string, IControlCenterModule> modules = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Control> pluginViews = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> moduleLoadIssues = new();

    private readonly BuiltInCorrection colorCorrection;
    private readonly BuiltInCorrection mouseCorrection;

    private IEnumerable<IControlCenterCorrectionModule> Corrections
    {
        get
        {
            yield return colorCorrection;
            yield return mouseCorrection;
            foreach (var correction in modules.Values.OfType<IControlCenterCorrectionModule>())
                yield return correction;
        }
    }

    private sealed class BuiltInCorrection(Func<bool> isEnabled, Action<bool> setEnabled) : IControlCenterCorrectionModule
    {
        public bool IsEnabled => isEnabled();

        public void SetEnabled(bool enabled) => setEnabled(enabled);
    }

    private void LoadModules()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "Modules");
        Directory.CreateDirectory(folder);
        foreach (string path in Directory.EnumerateFiles(folder, "*.dll"))
        {
            try
            {
                Assembly assembly = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.GetFullPath(path));
                foreach (Type type in assembly.GetTypes().Where(type => !type.IsAbstract && typeof(IControlCenterModule).IsAssignableFrom(type)))
                    if (Activator.CreateInstance(type) is IControlCenterModule module) modules[module.Id] = module;
            }
            catch (Exception exception)
            {
                moduleLoadIssues.Add($"{Path.GetFileName(path)}: {exception.GetBaseException().Message}");
            }
        }
    }

    private void PopulatePlugin(string id, Panel host, string title, string description)
    {
        foreach (Control old in host.Controls.Cast<Control>().ToArray())
        {
            host.Controls.Remove(old);
            old.Dispose();
        }
        pluginViews.Remove(id);
        string statusText = "미완성 · 개발 예정";
        string detailsText = description;
        if (modules.TryGetValue(id, out var module) && targetPicker.SelectedItem is WindowChoice target)
        {
            try
            {
                var view = module.CreateView(new ControlCenterModuleContext(target.Handle));
                view.Dock = DockStyle.Fill;
                view.AccessibleName = module.DisplayName;
                host.Controls.Add(view);
                pluginViews[id] = view;
                RouteWheelToIntegratedPage(view);
                return;
            }
            catch (Exception exception)
            {
                statusText = "모듈 연결 오류";
                detailsText = ControlCenterLanguage.Pick($"{module.DisplayName} 화면을 만들지 못했습니다.", $"Could not create the {module.DisplayName} view.") + $"\n{exception.GetBaseException().Message}";
            }
        }
        else if (moduleLoadIssues.Count > 0)
        {
            detailsText += ControlCenterLanguage.Pick("\nDLL 로드 확인: ", "\nCheck DLL load: ") + moduleLoadIssues[0];
        }
        var status = new Label { Text = statusText, AutoSize = true, ForeColor = statusText.StartsWith("모듈", StringComparison.Ordinal) ? Color.FromArgb(255, 145, 125) : Accent, Font = new Font(UiFont, 10F, FontStyle.Bold), Location = new Point(14, 13) };
        var titleLabel = new Label { Text = title, AutoSize = true, ForeColor = TextMain, Font = new Font(UiFont, 12F, FontStyle.Bold), Location = new Point(14, 38) };
        var details = new Label { Text = detailsText, AutoSize = true, MaximumSize = new Size(405, 0), ForeColor = TextMuted, Font = new Font(UiFont, 10F), Location = new Point(14, 70) };
        host.Controls.AddRange([status, titleLabel, details]);
        ControlCenterLanguage.Apply(host);
    }

    private void PopulatePluginViews()
    {
        const string description = "미완성 기능입니다. 담당 개발자가 구현한 뒤 이 영역에 연결됩니다.";
        PopulatePlugin("fov", fovModuleHost, "FOV 보정", description);
        autoFitModuleCard.Visible = modules.ContainsKey("auto-fit") && targetPicker.SelectedItem is WindowChoice;
        if (modules.ContainsKey("auto-fit"))
            PopulatePlugin("auto-fit", autoFitModuleHost, "자동맞춤 모듈", description);
    }
}
