using ControlCenter.Modules;
using MotionSickness.Common;
using WindowRecorder;

namespace ControlCenter;

public sealed partial class MainForm
{
    private static readonly string DataDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MotionSicknessDetector");
    private static readonly string SettingsDirectory = Path.Combine(DataDirectory, "settings");
    private static readonly string SettingsPath = Path.Combine(SettingsDirectory, "current.json");

    private readonly Label autoFitSummary = new()
    {
        Location = new Point(16, 93), Size = new Size(398, 92), ForeColor = TextMain,
        BackColor = Color.Transparent, Font = BodyFont
    };
    private readonly Label autoFitStatus = new()
    {
        Location = new Point(16, 187), Size = new Size(398, 55), ForeColor = TextMuted,
        BackColor = Color.Transparent, Font = BodyFont
    };
    private readonly TextBox settingsHex = new()
    {
        Location = new Point(16, 42), Size = new Size(398, 88), Multiline = true,
        ScrollBars = ScrollBars.Vertical, MaxLength = 8192, BackColor = MainPanelSurface, ForeColor = TextMain,
        AccessibleName = "보정 설정 HEX"
    };
    private Label? fovValueLabel;
    private double? fovDegrees;
    private string? fovClassification;
    private bool applyingCorrectionSettings;

    private void BuildAutoFitPage()
    {
        var content = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false,
            AutoScroll = true, BackColor = Color.Transparent
        };

        var fitCard = NewCard(430, 244);
        var loadAnalysis = AccentButton("분석 결과 열고 적용");
        loadAnalysis.Location = new Point(16, 44);
        loadAnalysis.Click += async (_, _) =>
        {
            loadAnalysis.Enabled = false;
            try { await FitFromAnalysisAsync(); }
            finally { if (!loadAnalysis.IsDisposed) loadAnalysis.Enabled = true; }
        };
        fitCard.Controls.AddRange([CardTitle("영상 분석 기반 자동맞춤"), loadAnalysis, autoFitSummary, autoFitStatus]);

        var hexCard = NewCard(430, 186);
        var importHex = QuietButton("HEX 가져오기");
        importHex.Location = new Point(16, 138);
        importHex.Click += (_, _) => RunSettingsAction("HEX 가져오기", () =>
        {
            ApplyCorrectionSettings(CorrectionSettings.ImportHex(settingsHex.Text));
            autoFitStatus.Text = "HEX 보정 설정을 적용했습니다.";
        });
        var exportHex = QuietButton("HEX 내보내기");
        exportHex.Location = new Point(173, 138);
        exportHex.Click += (_, _) =>
        {
            settingsHex.Text = CaptureCorrectionSettings().ExportHex();
            settingsHex.Focus();
            settingsHex.SelectAll();
            autoFitStatus.Text = "선택된 HEX를 복사해 공유할 수 있습니다.";
        };
        hexCard.Controls.AddRange([CardTitle("보정 설정 HEX"), settingsHex, importHex, exportHex]);

        autoFitModuleCard.Controls.Add(autoFitModuleHost);
        content.Controls.AddRange([fitCard, hexCard, autoFitModuleCard]);
        pages[2].Controls.Add(content);
    }

    private async Task FitFromAnalysisAsync()
    {
        try
        {
            Directory.CreateDirectory(VideoAnalysisFile.DefaultDirectory);
            using var dialog = new OpenFileDialog
            {
                Title = "자동맞춤에 사용할 영상 분석 결과",
                Filter = VideoAnalysisFile.DialogFilter,
                InitialDirectory = VideoAnalysisFile.DefaultDirectory,
                RestoreDirectory = true
            };
            if (dialog.ShowDialog(drawerPopup) != DialogResult.OK) return;

            autoFitStatus.Text = "분석 결과를 읽는 중입니다.";
            var analysis = await Task.Run(() => VideoAnalysisFile.Load(dialog.FileName));
            if (IsDisposed) return;
            ApplyCorrectionSettings(CaptureCorrectionSettings().FitTo(analysis));

            var details = new List<string>();
            if (analysis.Samples.Count == 0) details.Add("밝기·색상 샘플 없음");
            if (analysis.MouseSpeedSampleCount == 0 || analysis.AverageMouseSpeed <= 0) details.Add("마우스 속도 샘플 없음");
            if (analysis.FovDegrees is null && string.IsNullOrWhiteSpace(analysis.FovClassification)) details.Add("FOV 판별값 없음");
            autoFitStatus.Text = details.Count == 0 ? "분석 결과를 적용했습니다." : $"분석 결과 적용 · {string.Join(" / ", details)}";
        }
        catch (Exception exception)
        {
            if (IsDisposed) return;
            autoFitStatus.Text = "분석 결과를 적용하지 못했습니다.";
            ShowSettingsError("자동맞춤", exception);
        }
    }

    private CorrectionSettings CaptureCorrectionSettings() => new()
    {
        BrightnessStrength = brightnessStrength.Value,
        DarkThreshold = (int)darkThreshold.Value,
        ColorModeIndex = colorModeIndex,
        ShowReferencePoint = referencePoint.Checked,
        MouseMaximumSpeed = mouseSpeedSlider.Value,
        MouseSensitivity = mouseSensitivitySlider.Value,
        MouseSmoothing = mouseSmoothing.Value,
        FovDegrees = fovDegrees,
        FovClassification = fovClassification
    };

    private void ApplyCorrectionSettings(CorrectionSettings settings)
    {
        if ((settings.FovDegrees != fovDegrees || settings.FovClassification != fovClassification) &&
            targetPicker.SelectedItem is WindowChoice target && modules.TryGetValue("fov", out var module) &&
            module is IControlCenterFovSettings fov)
            fov.ApplyFovSettings(target.Handle, settings.FovDegrees, settings.FovClassification);

        applyingCorrectionSettings = true;
        try
        {
            brightnessStrength.Value = settings.BrightnessStrength;
            darkThreshold.Value = settings.DarkThreshold;
            colorModeIndex = settings.ColorModeIndex;
            colorModeButton.Text = CalmFilter.ColorFilterModes.Names[colorModeIndex];
            referencePoint.Checked = settings.ShowReferencePoint;
            mouseSpeedSlider.Value = settings.MouseMaximumSpeed;
            mouseSensitivitySlider.Value = settings.MouseSensitivity;
            mouseSmoothing.Value = settings.MouseSmoothing;
            fovDegrees = settings.FovDegrees;
            fovClassification = settings.FovClassification;
        }
        finally
        {
            applyingCorrectionSettings = false;
        }
        ApplyColorSettings();
        ApplyMouseSettings();
        if (fovValueLabel is not null) fovValueLabel.Text = $"분석 FOV  {FormatFov()}";
        RefreshAutoFitSummary();
    }

    private void ApplyMouseSettings()
    {
        mouse.SetMaximumSpeed(mouseSpeedSlider.Value);
        mouse.SetSensitivity(mouseSensitivitySlider.Value);
        mouse.SetSmoothing(mouseSmoothing.Value);
    }

    private void RefreshAutoFitSummary()
    {
        autoFitSummary.Text = $"FOV  {FormatFov()}\n" +
            $"밝기  임곗값 {darkThreshold.Value:0} · 필터 감도 {brightnessStrength.Value}%\n" +
            $"색상  {CalmFilter.ColorFilterModes.Names[colorModeIndex]}\n" +
            $"마우스  절대 감도 {mouseSensitivitySlider.Value}% · 최대 {mouseSpeedSlider.Value:N0} counts/s";
    }

    private string FormatFov()
    {
        string? label = fovClassification?.ToLowerInvariant() switch
        {
            "narrow" => "좁음",
            "medium" => "보통",
            "wide" => "넓음",
            _ => fovClassification
        };
        if (string.IsNullOrWhiteSpace(label)) return fovDegrees is double degrees ? $"{degrees:0.#}°" : "미설정";
        return fovDegrees is double angle ? $"{label} · {angle:0.#}°" : label;
    }

    private void SaveCurrentSettings() => RunSettingsAction("현재 보정 설정 저장", () =>
    {
        CaptureCorrectionSettings().Save(SettingsPath);
        MessageBox.Show(drawerPopup, $"현재 보정 설정을 저장했습니다.\n{SettingsPath}",
            "보정 설정 저장", MessageBoxButtons.OK, MessageBoxIcon.Information);
    });

    private void LoadCurrentSettings() => RunSettingsAction("보정 설정 불러오기", () =>
    {
        string path = SettingsPath;
        if (!File.Exists(path))
        {
            Directory.CreateDirectory(SettingsDirectory);
            using var dialog = new OpenFileDialog
            {
                Title = "보정 설정 불러오기", Filter = "보정 설정 (*.json)|*.json",
                InitialDirectory = SettingsDirectory, RestoreDirectory = true
            };
            if (dialog.ShowDialog(drawerPopup) != DialogResult.OK) return;
            path = dialog.FileName;
        }
        ApplyCorrectionSettings(CorrectionSettings.Load(path));
        MessageBox.Show(drawerPopup, $"보정 설정을 적용했습니다.\n{path}",
            "보정 설정 불러오기", MessageBoxButtons.OK, MessageBoxIcon.Information);
    });

    private void RunSettingsAction(string title, Action action)
    {
        try { action(); }
        catch (Exception exception) { ShowSettingsError(title, exception); }
    }

    private void ShowSettingsError(string title, Exception exception) =>
        MessageBox.Show(drawerPopup.Visible ? drawerPopup : this, exception.GetBaseException().Message,
            title, MessageBoxButtons.OK, MessageBoxIcon.Error);
}
