using ControlCenter.Modules;
using System.Security.Cryptography;
using System.Text.Json;
using WindowRecorder;

namespace ControlCenter;

public sealed partial class MainForm
{
    private static readonly string DataDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MotionSicknessDetector");
    private static readonly string SettingsDirectory = Path.Combine(DataDirectory, "settings");
    private static readonly string SettingsPath = Path.Combine(SettingsDirectory, "current.json");
    private const string NoAnalysisReports = "데이터 탭에서 영상을 분석하거나 분석 결과를 저장하세요.";

    private readonly ComboBox autoFitReportPicker = new()
    {
        Location = new Point(16, 44), Width = 398, DropDownStyle = ComboBoxStyle.DropDownList,
        AccessibleName = "저장된 분석 결과", Font = BodyFont
    };

    private readonly Label autoFitSummary = new()
    {
        Location = new Point(16, 128), Size = new Size(398, 99), ForeColor = TextMain,
        BackColor = Color.Transparent, Font = BodyFont
    };
    private readonly Label autoFitStatus = new()
    {
        Location = new Point(16, 230), Size = new Size(398, 49), ForeColor = TextMuted,
        BackColor = Color.Transparent, Font = BodyFont
    };
    private readonly TextBox settingsHex = new()
    {
        Location = new Point(16, 42), Size = new Size(398, 88), Multiline = true,
        ScrollBars = ScrollBars.Vertical, MaxLength = 8192, BackColor = MainPanelSurface, ForeColor = TextMain,
        AccessibleName = "보정 설정 HEX"
    };
    private Dictionary<string, AutoFitAnalysis> autoFitAnalyses = new(StringComparer.OrdinalIgnoreCase);
    private bool fittingAnalyses;
    private bool applyingCorrectionSettings;
    private IntPtr autoFitTargetWindow;
    private int autoFitTargetRevision;

    private void BuildAutoFitPage()
    {
        var content = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false,
            AutoScroll = true, BackColor = Color.Transparent
        };

        var fitCard = NewCard(430, 331);
        var loadAnalysis = AccentButton("선택한 결과 적용");
        loadAnalysis.Location = new Point(16, 79);
        loadAnalysis.Enabled = false;
        autoFitReportPicker.DropDown += (_, _) => RefreshAutoFitReports();
        autoFitReportPicker.SelectedIndexChanged += (_, _) =>
            loadAnalysis.Enabled = autoFitReportPicker.Enabled && autoFitReportPicker.SelectedItem is AnalysisReport;
        loadAnalysis.Click += async (_, _) =>
        {
            if (autoFitReportPicker.SelectedItem is not AnalysisReport report) return;
            loadAnalysis.Enabled = false;
            autoFitReportPicker.Enabled = false;
            try { await FitFromAnalysisAsync(report); }
            finally
            {
                if (!IsDisposed)
                {
                    autoFitReportPicker.Enabled = true;
                    loadAnalysis.Enabled = autoFitReportPicker.SelectedItem is AnalysisReport;
                }
            }
        };
        var addReports = QuietButton("분석 JSON 여러 개 추가");
        addReports.Location = new Point(16, 282);
        var clearReports = QuietButton("누적 초기화");
        clearReports.Location = new Point(252, 282);
        addReports.Click += async (_, _) =>
        {
            using var dialog = new OpenFileDialog
            {
                Filter = VideoAnalysisFile.DialogFilter, Multiselect = true,
                InitialDirectory = VideoAnalysisFile.DefaultDirectory,
                Title = L("누적할 분석 결과 선택")
            };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            addReports.Enabled = clearReports.Enabled = loadAnalysis.Enabled = autoFitReportPicker.Enabled = false;
            try { await FitFromAnalysesAsync(dialog.FileNames); }
            finally
            {
                if (!IsDisposed)
                {
                    addReports.Enabled = clearReports.Enabled = autoFitReportPicker.Enabled = true;
                    loadAnalysis.Enabled = autoFitReportPicker.SelectedItem is AnalysisReport;
                }
            }
        };
        clearReports.Click += (_, _) =>
        {
            autoFitTargetRevision++;
            autoFitAnalyses.Clear();
            autoFitSummary.Text = string.Empty;
            autoFitStatus.Text = L("누적 분석 목록을 초기화했습니다.");
        };
        fitCard.Controls.AddRange([addReports, clearReports]);
        fitCard.Controls.AddRange([CardTitle("영상 분석 기반 자동맞춤"), autoFitReportPicker, loadAnalysis, autoFitSummary, autoFitStatus]);

        var hexCard = NewCard(430, 186);
        var importHex = QuietButton("HEX 가져오기");
        importHex.Location = new Point(16, 138);
        importHex.Click += (_, _) => RunSettingsAction("HEX 가져오기", () =>
        {
            ApplyCorrectionSettings(CorrectionSettings.ImportHex(settingsHex.Text));
            autoFitStatus.Text = L("HEX 보정 설정을 적용했습니다.");
        });
        var exportHex = QuietButton("HEX 내보내기");
        exportHex.Location = new Point(173, 138);
        exportHex.Click += (_, _) =>
        {
            settingsHex.Text = CaptureCorrectionSettings().ExportHex();
            settingsHex.Focus();
            settingsHex.SelectAll();
            autoFitStatus.Text = L("선택된 HEX를 복사해 공유할 수 있습니다.");
        };
        hexCard.Controls.AddRange([CardTitle("보정 설정 HEX"), settingsHex, importHex, exportHex]);

        autoFitModuleCard.Controls.Add(autoFitModuleHost);
        content.Controls.AddRange([fitCard, hexCard, autoFitModuleCard]);
        pages[2].Controls.Add(content);
    }

    private void RefreshAutoFitReports()
    {
        if (!autoFitReportPicker.Enabled) return;
        try
        {
            Directory.CreateDirectory(VideoAnalysisFile.DefaultDirectory);
            string? previous = (autoFitReportPicker.SelectedItem as AnalysisReport)?.Path;
            var reports = new DirectoryInfo(VideoAnalysisFile.DefaultDirectory).EnumerateFiles("*.json")
                .Concat(new DirectoryInfo(VideoAnalysisFile.StorageDirectory).EnumerateFiles("*.json"))
                .OrderByDescending(file => file.LastWriteTimeUtc)
                .ThenBy(file => file.Name, StringComparer.CurrentCultureIgnoreCase)
                .Select(file => new AnalysisReport(file.FullName, file.DirectoryName == VideoAnalysisFile.DefaultDirectory
                    ? file.Name : $"{file.Name} · {L("이전 폴더")}"))
                .ToArray();

            if (autoFitReportPicker.Items.Cast<AnalysisReport>().SequenceEqual(reports))
            {
                if (reports.Length == 0) autoFitStatus.Text = L(NoAnalysisReports);
                return;
            }

            autoFitReportPicker.BeginUpdate();
            try
            {
                autoFitReportPicker.Items.Clear();
                autoFitReportPicker.Items.AddRange(reports);
                int previousIndex = Array.FindIndex(reports, report => report.Path == previous);
                autoFitReportPicker.SelectedIndex = reports.Length == 0 ? -1 : Math.Max(0, previousIndex);
            }
            finally { autoFitReportPicker.EndUpdate(); }
            if (reports.Length == 0) autoFitStatus.Text = L(NoAnalysisReports);
            else if (autoFitStatus.Text == L(NoAnalysisReports)) autoFitStatus.Text = string.Empty;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            autoFitStatus.Text = L("분석 결과 폴더를 읽지 못했습니다.");
        }
    }

    private Task FitFromAnalysisAsync(AnalysisReport report) => FitFromAnalysesAsync([report.Path]);

    private async Task FitFromAnalysesAsync(IEnumerable<string> paths)
    {
        if (fittingAnalyses) return;
        fittingAnalyses = true;
        int targetRevision = autoFitTargetRevision;
        try
        {
            autoFitStatus.Text = L("분석 결과를 읽는 중입니다.");
            string[] selectedPaths = paths.Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            var loaded = await Task.Run(() => selectedPaths.ToDictionary(
                path => path, AutoFitAnalysis.Load, StringComparer.OrdinalIgnoreCase));
            if (IsDisposed || targetRevision != autoFitTargetRevision) return;

            var combined = new Dictionary<string, AutoFitAnalysis>(autoFitAnalyses, StringComparer.OrdinalIgnoreCase);
            foreach (var entry in loaded) combined[entry.Key] = entry.Value;

            var unique = combined.DistinctBy(entry => entry.Value.ContentHash)
                .ToDictionary(entry => entry.Key, entry => entry.Value, StringComparer.OrdinalIgnoreCase);
            var analyses = unique.Values.Select(entry => entry.Analysis).ToArray();
            int duplicateCount = combined.Count - unique.Count;
            bool hasVideoSamples = analyses.Any(analysis => analysis.Samples.Count > 0);
            bool hasMouseSamples = analyses.Any(analysis =>
                analysis.MouseSpeedSampleCount > 0 && analysis.AverageMouseSpeed > 0);
            if (!hasVideoSamples && !hasMouseSamples)
            {
                autoFitStatus.Text = L("이 파일에 자동맞춤에 사용할 샘플이 없습니다.");
                return;
            }
            CorrectionSettings applied = CaptureCorrectionSettings().FitTo(analyses);
            ApplyCorrectionSettings(applied);
            autoFitAnalyses = unique;
            string videoSettings = hasVideoSamples
                ? ControlCenterLanguage.Pick(
                    $"밝기  임곗값 {applied.DarkThreshold} · 필터 감도 {applied.BrightnessStrength}%\n",
                    $"Brightness  threshold {applied.DarkThreshold} · filter strength {applied.BrightnessStrength}%\n") +
                    $"{ControlCenterLanguage.Pick("색상", "Color")}  {L(CalmFilter.ColorFilterModes.Names[applied.ColorModeIndex])}"
                : ControlCenterLanguage.Pick("밝기·색상  샘플 없음", "Brightness · color  no samples");
            string mouseSettings = hasMouseSamples
                ? ControlCenterLanguage.Pick(
                    $"마우스  절대 감도 {applied.MouseSensitivity}% · 최대 {applied.MouseMaximumSpeed:N0} counts/s",
                    $"Mouse  sensitivity {applied.MouseSensitivity}% · max {applied.MouseMaximumSpeed:N0} counts/s")
                : ControlCenterLanguage.Pick("마우스  샘플 없음", "Mouse  no samples");
            autoFitSummary.Text = ControlCenterLanguage.Pick(
                $"최근 자동맞춤\n누적 {autoFitAnalyses.Count}개 · 결과별 동일 가중 평균\n",
                $"Latest auto-fit\n{autoFitAnalyses.Count} results · equal weight each\n") + $"{videoSettings}\n{mouseSettings}";
            autoFitStatus.Text = duplicateCount == 0
                ? L("분석 결과를 적용했습니다.")
                : ControlCenterLanguage.Pick($"중복 {duplicateCount}개를 제외하고 적용했습니다.", $"Applied, skipping {duplicateCount} duplicates.");
        }
        catch (Exception exception)
        {
            if (IsDisposed || targetRevision != autoFitTargetRevision) return;
            autoFitStatus.Text = L("분석 결과를 적용하지 못했습니다.");
            ShowSettingsError("자동맞춤", exception);
        }
        finally
        {
            fittingAnalyses = false;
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
        MouseSmoothing = mouseSmoothing.Value
    };

    private void ApplyCorrectionSettings(CorrectionSettings settings)
    {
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
        }
        finally
        {
            applyingCorrectionSettings = false;
        }
        ApplyColorSettings();
        ApplyMouseSettings();
    }

    private void ApplyMouseSettings()
    {
        mouse.SetMaximumSpeed(mouseSpeedSlider.Value);
        mouse.SetSensitivity(mouseSensitivitySlider.Value);
        mouse.SetSmoothing(mouseSmoothing.Value);
    }

    private void UpdateAutoFitTarget(IntPtr target)
    {
        if (target == autoFitTargetWindow) return;
        autoFitTargetWindow = target;
        autoFitTargetRevision++;
        autoFitAnalyses.Clear();
        autoFitSummary.Text = string.Empty;
        autoFitStatus.Text = string.Empty;
    }

    private sealed record AnalysisReport(string Path, string DisplayName)
    {
        public override string ToString() => DisplayName;
    }

    private sealed record AutoFitAnalysis(VideoAnalysis Analysis, string ContentHash)
    {
        public static AutoFitAnalysis Load(string path)
        {
            VideoAnalysis analysis = VideoAnalysisFile.Load(path);
            // Exported copies and refreshed FOV labels can contain the same recorded measurements.
            byte[] content = JsonSerializer.SerializeToUtf8Bytes(new
            {
                analysis.FilePath,
                analysis.DurationSeconds,
                analysis.MouseSpeedUnit,
                analysis.Samples
            });
            return new AutoFitAnalysis(analysis, Convert.ToHexString(SHA256.HashData(content)));
        }
    }

    private void SaveCurrentSettings() => RunSettingsAction("현재 보정 설정 저장", () =>
    {
        CaptureCorrectionSettings().Save(SettingsPath);
        MessageBox.Show(drawerPopup, ControlCenterLanguage.Pick("현재 보정 설정을 저장했습니다.", "Saved the correction settings.") + $"\n{SettingsPath}",
            L("보정 설정 저장"), MessageBoxButtons.OK, MessageBoxIcon.Information);
    });

    private void LoadCurrentSettings() => RunSettingsAction("보정 설정 불러오기", () =>
    {
        string path = SettingsPath;
        if (!File.Exists(path))
        {
            Directory.CreateDirectory(SettingsDirectory);
            using var dialog = new OpenFileDialog
            {
                Title = L("보정 설정 불러오기"), Filter = ControlCenterLanguage.Pick("보정 설정 (*.json)|*.json", "Correction settings (*.json)|*.json"),
                InitialDirectory = SettingsDirectory, RestoreDirectory = true
            };
            if (dialog.ShowDialog(drawerPopup) != DialogResult.OK) return;
            path = dialog.FileName;
        }
        ApplyCorrectionSettings(CorrectionSettings.Load(path));
        MessageBox.Show(drawerPopup, ControlCenterLanguage.Pick("보정 설정을 적용했습니다.", "Applied the correction settings.") + $"\n{path}",
            L("보정 설정 불러오기"), MessageBoxButtons.OK, MessageBoxIcon.Information);
    });

    private void RunSettingsAction(string title, Action action)
    {
        try { action(); }
        catch (Exception exception) { ShowSettingsError(title, exception); }
    }

    private void ShowSettingsError(string title, Exception exception) =>
        MessageBox.Show(drawerPopup.Visible ? drawerPopup : this, L(exception.GetBaseException().Message),
            L(title), MessageBoxButtons.OK, MessageBoxIcon.Error);
}
