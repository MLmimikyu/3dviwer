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
                Title = "누적할 분석 결과 선택"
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
            autoFitStatus.Text = "누적 분석 목록을 초기화했습니다.";
        };
        fitCard.Controls.AddRange([addReports, clearReports]);
        fitCard.Controls.AddRange([CardTitle("영상 분석 기반 자동맞춤"), autoFitReportPicker, loadAnalysis, autoFitSummary, autoFitStatus]);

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

        content.Controls.AddRange([fitCard, hexCard]);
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
                    ? file.Name : $"{file.Name} · 이전 폴더"))
                .ToArray();

            if (autoFitReportPicker.Items.Cast<AnalysisReport>().SequenceEqual(reports))
            {
                if (reports.Length == 0) autoFitStatus.Text = NoAnalysisReports;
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
            if (reports.Length == 0) autoFitStatus.Text = NoAnalysisReports;
            else if (autoFitStatus.Text == NoAnalysisReports) autoFitStatus.Text = string.Empty;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            autoFitStatus.Text = "분석 결과 폴더를 읽지 못했습니다.";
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
            autoFitStatus.Text = "분석 결과를 읽는 중입니다.";
            string[] selectedPaths = paths.Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            var loaded = await Task.Run(() => selectedPaths.ToDictionary(
                path => path, AutoFitAnalysis.Load, StringComparer.OrdinalIgnoreCase));
            if (IsDisposed || targetRevision != autoFitTargetRevision) return;

            var combined = new Dictionary<string, AutoFitAnalysis>(autoFitAnalyses, StringComparer.OrdinalIgnoreCase);
            foreach (var entry in loaded) combined[entry.Key] = entry.Value;

            var unique = combined.GroupBy(entry => entry.Value.ContentHash)
                .Select(group => group.MaxBy(entry =>
                {
                    VideoAnalysis analysis = entry.Value.Analysis;
                    double confidence = CorrectionAutoFit.ReliableFovConfidence(analysis);
                    bool selectedFov = confidence > 0 && loaded.ContainsKey(entry.Key);
                    bool hasVideoFov = confidence > 0 && analysis.Fov.ModelVersion is FovPrediction.VideoModelVersion or FovPrediction.GpModelVersion;
                    return (selectedFov, hasVideoFov, confidence);
                }))
                .ToDictionary(entry => entry.Key, entry => entry.Value, StringComparer.OrdinalIgnoreCase);
            var analyses = unique.Values.Select(entry => entry.Analysis).ToArray();
            int duplicateCount = combined.Count - unique.Count;
            var fit = await Task.Run(() => CorrectionAutoFit.Calculate(analyses));
            if (IsDisposed || targetRevision != autoFitTargetRevision) return;
            if (!fit.HasSettings)
            {
                autoFitStatus.Text = "이 파일에 자동맞춤에 사용할 샘플이 없습니다.";
                return;
            }
            CorrectionSettings applied = fit.ApplyTo(CaptureCorrectionSettings());
            ApplyCorrectionSettings(applied);
            autoFitAnalyses = unique;
            string videoSettings = fit.HasVideo
                ? $"밝기  임곗값 {applied.DarkThreshold} · 필터 감도 {applied.BrightnessStrength}%\n" +
                    $"색상  {CalmFilter.ColorFilterModes.Names[applied.ColorModeIndex]}"
                : "밝기·색상  샘플 없음";
            string mouseSettings = fit.HasMouse
                ? $"마우스  절대 감도 {applied.MouseSensitivity}% · 최대 {applied.MouseMaximumSpeed:N0} counts/s"
                : "마우스  샘플 없음";
            autoFitSummary.Text = $"최근 자동맞춤\n누적 {autoFitAnalyses.Count}개\n{videoSettings}\n{mouseSettings}";
            autoFitStatus.Text = duplicateCount == 0
                ? "분석 결과를 적용했습니다."
                : $"중복 {duplicateCount}개를 제외하고 적용했습니다.";
            autoFitStatus.Text += fit.FovWarpStrength is int strength
                ? $" FOV 보정 강도 {strength}%."
                : " 자동맞춤에 사용할 FOV 값이 없습니다.";
        }
        catch (Exception exception)
        {
            if (IsDisposed || targetRevision != autoFitTargetRevision) return;
            autoFitStatus.Text = "분석 결과를 적용하지 못했습니다.";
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
        MouseSmoothing = mouseSmoothing.Value,
        FovWarpStrength = fov.WarpStrength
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
            if (settings.FovWarpStrength is int strength)
                fov.WarpStrength = strength;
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
