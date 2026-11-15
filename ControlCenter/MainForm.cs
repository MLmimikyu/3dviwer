using System.Reflection;
using System.Runtime.Loader;
using ControlCenter.Modules;

namespace ControlCenter;

internal sealed record WindowChoice(IntPtr Handle, string Title)
{
    public override string ToString() => Title;
}

public sealed class MainForm : Form
{
    private static readonly Color Base = Color.FromArgb(26, 36, 56);
    private static readonly Color Surface = Color.FromArgb(34, 47, 70);
    private static readonly Color Card = Color.FromArgb(44, 60, 87);
    private static readonly Color TextMain = Color.FromArgb(245, 248, 255);
    private static readonly Color TextMuted = Color.FromArgb(187, 201, 223);
    private static readonly Color Accent = Color.FromArgb(107, 164, 255);

    private readonly TableLayoutPanel shell = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(1), Margin = Padding.Empty };
    private readonly ComboBox targetPicker = new() { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, IntegralHeight = false, Font = new Font("Segoe UI", 9F) };
    private readonly Label targetMessage = new() { AutoSize = true, ForeColor = TextMuted, Font = new Font("Segoe UI", 8F) };
    private readonly Button refreshButton = new() { Text = "↻", Width = 34, Height = 32, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand };
    private readonly Button correctionToggle = new() { Text = "모두 켜기", Width = 96, Height = 32, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand, Enabled = false };
    private readonly Button[] tabs = new Button[4];
    private readonly Panel drawer = new() { Dock = DockStyle.Fill, BackColor = Base, Visible = false, Margin = Padding.Empty };
    private readonly Panel[] pages = new Panel[4];
    private readonly FlowLayoutPanel correctionContent = new() { Dock = DockStyle.Fill, AutoScroll = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Color.Transparent };
    private readonly Panel fovModuleHost = new() { Dock = DockStyle.Fill, BackColor = Color.Transparent };
    private readonly Panel autoFitModuleHost = new() { Dock = DockStyle.Fill, BackColor = Color.Transparent };
    private readonly Panel recordingPage = new() { Dock = DockStyle.Fill, BackColor = Color.Transparent, Padding = new Padding(14), Visible = false };
    private readonly Panel dataPage = new() { Dock = DockStyle.Fill, BackColor = Color.Transparent, Padding = new Padding(14), Visible = false };
    private readonly Panel backendHost = new() { Visible = true, Size = new Size(1, 1), Location = new Point(-2, -2) };
    private readonly WindowRecorder.MainForm recorder = new() { IntegratedMode = true };
    private readonly CalmFilter.MainForm calm = new() { IntegratedMode = true };
    private readonly MouseSmootherWindows.MainForm mouse = new() { IntegratedMode = true };
    private readonly Dictionary<string, IControlCenterModule> modules = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Control> pluginViews = new(StringComparer.OrdinalIgnoreCase);
    private readonly TrackBar brightnessStrength = new() { Minimum = 0, Maximum = 100, Value = 55, TickFrequency = 10, Width = 230 };
    private readonly NumericUpDown darkThreshold = new() { Minimum = 20, Maximum = 140, Value = 75, Width = 82 };
    private readonly ComboBox colorMode = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 240 };
    private readonly CheckBox referencePoint = new() { Text = "중앙 기준점 표시", Checked = true, AutoSize = true, ForeColor = TextMain, BackColor = Color.Transparent };
    private readonly Button colorFilterButton;
    private readonly Label filterStatus = new() { AutoSize = true, ForeColor = TextMuted };
    private readonly TrackBar mouseSpeed = new() { Minimum = 50, Maximum = 20000, Value = 5000, TickFrequency = 1000, Width = 310 };
    private readonly Label mouseSpeedValue = new() { AutoSize = true, ForeColor = Accent, Font = new Font("Segoe UI", 11F, FontStyle.Bold) };
    private readonly Button mouseToggleButton;
    private readonly Button mouseRightTestButton;
    private readonly CheckBox cursorCapture = new() { Text = "마우스 커서 포함", Checked = true, AutoSize = true, ForeColor = TextMain, BackColor = Color.Transparent };
    private readonly Button recordStart = null!;
    private readonly Button recordPause = null!;
    private readonly Button recordStop = null!;
    private readonly Label recordStatus = new() { AutoSize = true, ForeColor = TextMuted };
    private readonly System.Windows.Forms.Timer stateTimer = new() { Interval = 400 };
    private readonly Button minimizeButton;
    private readonly Button expandButton;
    private readonly Button closeButton;
    private bool fillingTargets;
    private bool drawerOpen;
    private bool large;
    private int selectedTab = -1;
    private Point dragStart;
    private Point formStart;
    private bool dragging;

    public MainForm()
    {
        Text = "Motion Sickness Detector";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = true;
        TopMost = true;
        Opacity = 1.0; // Keep text fully opaque; the backdrop/panels supply translucency.
        BackColor = Base;
        ClientSize = new Size(474, 150);
        MinimumSize = new Size(454, 150);
        MaximumSize = new Size(720, 900);
        SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer, true);

        colorMode.Items.AddRange(["자동 균형", "어두운 장면 밝힘", "블루라이트 감소", "따뜻한 색상 고정"]);
        colorMode.SelectedIndex = 0;
        colorFilterButton = AccentButton("보정 켜기");
        mouseToggleButton = AccentButton("마우스 보정 시작");
        mouseRightTestButton = QuietButton("오른쪽 이동 1초 테스트");
        recordStart = AccentButton("● 녹화 시작");
        recordPause = QuietButton("일시정지");
        recordStop = QuietButton("■ 녹화 정지");

        shell.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        shell.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
        shell.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        shell.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        shell.BackColor = Base;
        Controls.Add(shell);

        shell.Controls.Add(BuildTitleBar(out minimizeButton, out expandButton, out closeButton), 0, 0);
        shell.Controls.Add(BuildTargetPicker(), 0, 1);
        shell.Controls.Add(BuildTabs(), 0, 2);
        shell.Controls.Add(drawer, 0, 3);
        BuildDrawerPages();
        BuildIntegratedPage();
        BuildRecordingPage();
        BuildDataPage();
        LoadModules();
        PopulatePlugin("fov", fovModuleHost, "FOV 보정", "나중에 별도 모듈로 연결할 수 있도록 준비된 자리입니다.");
        PopulatePlugin("auto-fit", autoFitModuleHost, "자동맞춤", "자동맞춤 기능은 별도 모듈로 연결할 수 있도록 준비했습니다.");

        backendHost.Controls.Add(recorder);
        backendHost.Controls.Add(calm);
        backendHost.Controls.Add(mouse);
        Controls.Add(backendHost);
        backendHost.SendToBack();
        calm.RequireSharedWindow();

        refreshButton.Click += (_, _) => RefreshTargets();
        correctionToggle.Click += (_, _) => ToggleAllCorrections();
        targetPicker.SelectedIndexChanged += (_, _) => OnTargetSelected();
        colorMode.SelectedIndexChanged += (_, _) => ApplyColorSettings();
        brightnessStrength.ValueChanged += (_, _) => ApplyColorSettings();
        darkThreshold.ValueChanged += (_, _) => ApplyColorSettings();
        referencePoint.CheckedChanged += (_, _) => ApplyColorSettings();
        colorFilterButton.Click += (_, _) =>
        {
            calm.SetFilterEnabled(!calm.IsFilterEnabled);
            UpdateFilterButton();
        };
        mouseSpeed.ValueChanged += (_, _) =>
        {
            mouse.SetMaximumSpeed(mouseSpeed.Value);
            mouseSpeedValue.Text = $"{mouseSpeed.Value:N0} counts/s";
        };
        mouseToggleButton.Click += (_, _) =>
        {
            mouse.SetCorrectionActive(!mouse.IsActive);
            UpdateMouseButton();
        };
        mouseRightTestButton.Click += (_, _) => mouse.StartRightwardDiagnostic();
        recordStart.Click += (_, _) => recorder.StartSelectedRecording();
        recordPause.Click += (_, _) => recorder.ToggleRecordingPause();
        recordStop.Click += (_, _) => recorder.StopActiveRecording();
        stateTimer.Tick += (_, _) => RefreshStatus();
        stateTimer.Start();

        Shown += (_, _) =>
        {
            DockToTopRight();
            backendHost.CreateControl();
            recorder.CreateControl();
            calm.CreateControl();
            mouse.CreateControl();
            RefreshTargets();
            ApplyColorSettings();
            mouse.SetMaximumSpeed(mouseSpeed.Value);
        };
        Resize += (_, _) => UpdateRoundedRegion();
        FormClosing += (_, e) =>
        {
            if (!recorder.ConfirmShutdown()) { e.Cancel = true; return; }
            stateTimer.Stop();
            SetAllCorrections(false);
            foreach (var view in pluginViews.Values) view.Dispose();
        };
    }

    private Control BuildTitleBar(out Button minimize, out Button expand, out Button close)
    {
        var bar = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent, Margin = Padding.Empty };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 5, RowCount = 1, Padding = new Padding(12, 0, 7, 0), BackColor = Color.Transparent };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 27));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 34));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 34));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 34));
        var mark = new Label { Text = "M", Dock = DockStyle.Fill, ForeColor = Color.White, BackColor = Accent, Font = new Font("Segoe UI", 10F, FontStyle.Bold), TextAlign = ContentAlignment.MiddleCenter, Margin = new Padding(0, 8, 0, 8) };
        var title = new Label { Text = "MOTION SICKNESS", Dock = DockStyle.Fill, ForeColor = TextMain, Font = new Font("Segoe UI", 8.5F, FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(10, 0, 0, 0), Cursor = Cursors.SizeAll };
        minimize = ChromeButton("−", "서랍 접기");
        expand = ChromeButton("□", "패널 크기 전환");
        close = ChromeButton("×", "종료");
        close.FlatAppearance.MouseOverBackColor = Color.FromArgb(169, 56, 69);
        layout.Controls.Add(mark, 0, 0);
        layout.Controls.Add(title, 1, 0);
        layout.Controls.Add(minimize, 2, 0);
        layout.Controls.Add(expand, 3, 0);
        layout.Controls.Add(close, 4, 0);
        bar.Controls.Add(layout);
        foreach (Control control in new Control[] { bar, layout, mark, title })
        {
            control.MouseDown += BeginDrag;
            control.MouseMove += ContinueDrag;
            control.MouseUp += (_, _) => dragging = false;
        }
        minimize.Click += (_, _) => CollapseDrawer();
        expand.Click += (_, _) => ToggleExpanded();
        close.Click += (_, _) => Close();
        return bar;
    }

    private Control BuildTargetPicker()
    {
        var card = new GlassPanel { Dock = DockStyle.Fill, Padding = new Padding(11, 5, 9, 5), Margin = new Padding(7, 2, 7, 2) };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 2, BackColor = Color.Transparent };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 74));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 38));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 16));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        targetMessage.Text = "먼저 사용할 창을 선택하세요";
        targetPicker.BackColor = Color.FromArgb(244, 247, 252);
        targetPicker.ForeColor = Color.FromArgb(30, 42, 63);
        refreshButton.FlatAppearance.BorderSize = 0;
        refreshButton.BackColor = Color.FromArgb(58, 79, 112);
        refreshButton.ForeColor = TextMain;
        correctionToggle.FlatAppearance.BorderSize = 0;
        correctionToggle.BackColor = Color.FromArgb(68, 119, 191);
        correctionToggle.ForeColor = Color.White;
        correctionToggle.Font = new Font("Segoe UI", 8F, FontStyle.Bold);
        correctionToggle.FlatAppearance.MouseOverBackColor = Color.FromArgb(83, 140, 216);
        layout.Controls.Add(targetMessage, 0, 0);
        layout.SetColumnSpan(targetMessage, 4);
        layout.Controls.Add(new Label { Text = "대상 창", Dock = DockStyle.Fill, ForeColor = TextMain, Font = new Font("Segoe UI", 8.4F, FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft }, 0, 1);
        layout.Controls.Add(targetPicker, 1, 1);
        layout.Controls.Add(refreshButton, 2, 1);
        layout.Controls.Add(correctionToggle, 3, 1);
        card.Controls.Add(layout);
        return card;
    }

    private Control BuildTabs()
    {
        var row = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 1, Padding = new Padding(7, 4, 7, 4), BackColor = Color.Transparent };
        string[] labels = ["통합보정", "녹화", "자동맞춤", "데이터"];
        for (int i = 0; i < labels.Length; i++)
        {
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
            int index = i;
            var button = new Button { Text = labels[i], Dock = DockStyle.Fill, FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(66, 83, 110), ForeColor = i == 3 ? TextMain : Color.FromArgb(117, 133, 157), Font = new Font("Segoe UI", 8.6F, FontStyle.Bold), Margin = new Padding(2, 1, 2, 1), Enabled = i == 3, Cursor = Cursors.Hand };
            button.FlatAppearance.BorderSize = 0;
            button.FlatAppearance.MouseOverBackColor = Color.FromArgb(77, 106, 151);
            button.Click += (_, _) => OpenTab(index);
            tabs[i] = button;
            row.Controls.Add(button, i, 0);
        }
        return row;
    }

    private void BuildDrawerPages()
    {
        pages[0] = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent, Visible = false, Padding = new Padding(3) };
        pages[1] = recordingPage;
        pages[2] = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent, Visible = false, Padding = new Padding(14) };
        pages[3] = dataPage;
        var autoCard = NewCard(430, 160);
        autoCard.Controls.Add(autoFitModuleHost);
        pages[2].Controls.Add(autoCard);
        foreach (var page in pages) drawer.Controls.Add(page);
    }

    private void BuildIntegratedPage()
    {
        var content = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Color.Transparent, Padding = new Padding(4) };
        content.Controls.Add(SectionTitle("화면 보정", "밝기와 색상을 선택한 창에 부드럽게 적용합니다."));

        var brightnessCard = NewCard(430, 202);
        brightnessCard.Controls.Add(CardTitle("밝기 · 색상"));
        AddRow(brightnessCard, "밝기 보정 강도", brightnessStrength, 42);
        AddRow(brightnessCard, "색상 모드", colorMode, 82);
        var darkRow = new FlowLayoutPanel { Location = new Point(16, 122), Width = 395, Height = 32, BackColor = Color.Transparent };
        darkRow.Controls.Add(new Label { Text = "어두운 장면 기준", AutoSize = true, ForeColor = TextMain, Margin = new Padding(0, 5, 12, 0) });
        darkRow.Controls.Add(darkThreshold);
        darkRow.Controls.Add(referencePoint);
        brightnessCard.Controls.Add(darkRow);
        brightnessCard.Controls.Add(colorFilterButton);
        colorFilterButton.Location = new Point(16, 164);
        filterStatus.Location = new Point(154, 172);
        brightnessCard.Controls.Add(filterStatus);
        content.Controls.Add(brightnessCard);

        content.Controls.Add(SectionTitle("마우스 보정", "선택한 창이 활성일 때만 적용됩니다. 게임 안에서는 Raw Input을 꺼야 합니다."));
        var mouseCard = NewCard(430, 132);
        mouseCard.Controls.Add(CardTitle("최대 상대 입력량"));
        mouseSpeedValue.Text = $"{mouseSpeed.Value:N0} counts/s";
        mouseSpeed.Location = new Point(16, 48);
        mouseSpeedValue.Location = new Point(335, 53);
        mouseCard.Controls.Add(mouseSpeed);
        mouseCard.Controls.Add(mouseSpeedValue);
        mouseToggleButton.Location = new Point(16, 88);
        mouseCard.Controls.Add(mouseToggleButton);
        mouseRightTestButton.Location = new Point(184, 88);
        mouseRightTestButton.Enabled = false;
        mouseCard.Controls.Add(mouseRightTestButton);
        content.Controls.Add(mouseCard);

        content.Controls.Add(SectionTitle("FOV 보정", "FOV 기능은 외부 모듈로 추가할 수 있습니다."));
        var fovCard = NewCard(430, 108);
        fovCard.Controls.Add(fovModuleHost);
        content.Controls.Add(fovCard);
        pages[0].Controls.Add(content);
    }

    private void BuildRecordingPage()
    {
        var content = new FlowLayoutPanel { Dock = DockStyle.Top, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, BackColor = Color.Transparent };
        content.Controls.Add(SectionTitle("현재 창 녹화", "위에서 선택한 창 하나만 녹화합니다."));
        var card = NewCard(430, 190);
        card.Controls.Add(CardTitle("녹화 제어"));
        cursorCapture.Location = new Point(16, 48);
        card.Controls.Add(cursorCapture);
        recordStart.Location = new Point(16, 86);
        recordPause.Location = new Point(150, 86);
        recordStop.Location = new Point(270, 86);
        recordPause.Enabled = false;
        recordStop.Enabled = false;
        card.Controls.AddRange([recordStart, recordPause, recordStop]);
        recordStatus.Location = new Point(16, 140);
        recordStatus.Text = "대기 중";
        card.Controls.Add(recordStatus);
        content.Controls.Add(card);
        recordingPage.Controls.Add(content);
    }

    private void BuildDataPage()
    {
        var content = new FlowLayoutPanel { Dock = DockStyle.Top, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, BackColor = Color.Transparent };
        content.Controls.Add(SectionTitle("데이터", "저장된 데이터와 과거 녹화 영상을 관리합니다."));
        var card = NewCard(430, 220);
        card.Controls.Add(CardTitle("로컬 파일"));
        var analyze = QuietButton("기존 영상 분석");
        analyze.Location = new Point(16, 52);
        analyze.Click += (_, _) => recorder.AnalyzeExistingVideo();
        var dataFolder = QuietButton("개인정보 데이터 폴더 열기");
        dataFolder.Location = new Point(16, 98);
        dataFolder.Click += OpenDataFolder;
        var videoFolder = QuietButton("테스트 영상 폴더 열기");
        videoFolder.Location = new Point(16, 144);
        videoFolder.Click += OpenVideoFolder;
        card.Controls.AddRange([analyze, dataFolder, videoFolder]);
        content.Controls.Add(card);
        dataPage.Controls.Add(content);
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
            catch { }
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
        if (modules.TryGetValue(id, out var module) && targetPicker.SelectedItem is WindowChoice target)
        {
            try
            {
                var view = module.CreateView(new ControlCenterModuleContext(target.Handle));
                view.Dock = DockStyle.Fill;
                host.Controls.Add(view);
                pluginViews[id] = view;
                return;
            }
            catch { }
        }
        var status = new Label { Text = "외부 모듈 대기", AutoSize = true, ForeColor = Accent, Font = new Font("Segoe UI", 8F, FontStyle.Bold), Location = new Point(14, 13) };
        var titleLabel = new Label { Text = title, AutoSize = true, ForeColor = TextMain, Font = new Font("Segoe UI", 10F, FontStyle.Bold), Location = new Point(14, 34) };
        var details = new Label { Text = description, AutoSize = true, ForeColor = TextMuted, Font = new Font("Segoe UI", 8F), Location = new Point(14, 60) };
        host.Controls.AddRange([status, titleLabel, details]);
    }

    private void RefreshTargets()
    {
        IntPtr previous = (targetPicker.SelectedItem as WindowChoice)?.Handle ?? IntPtr.Zero;
        recorder.RefreshWindowChoices();
        var choices = recorder.GetWindowChoices();
        fillingTargets = true;
        targetPicker.BeginUpdate();
        targetPicker.Items.Clear();
        targetPicker.Items.AddRange(choices.Select(choice => new WindowChoice(choice.Handle, choice.Title)).ToArray());
        targetPicker.SelectedItem = targetPicker.Items.Cast<WindowChoice>().FirstOrDefault(choice => choice.Handle == previous);
        targetPicker.EndUpdate();
        fillingTargets = false;
        OnTargetSelected();
    }

    private void OnTargetSelected()
    {
        if (fillingTargets) return;
        if (targetPicker.SelectedItem is not WindowChoice selected)
        {
            mouse.UseSharedWindow(IntPtr.Zero, string.Empty);
            targetMessage.Text = "먼저 사용할 창을 선택하세요";
            foreach (Button tab in tabs.Take(3)) tab.Enabled = false;
            correctionToggle.Enabled = false;
            SetAllCorrections(false);
            if (drawerOpen && selectedTab < 3) CollapseDrawer();
            return;
        }

        targetMessage.Text = "선택된 창  ·  " + (selected.Title.Length > 20 ? selected.Title[..20] + "…" : selected.Title);
        recorder.UseSharedWindow(selected.Handle, selected.Title);
        calm.ConfigureSharedWindow(selected.Handle, selected.Title);
        mouse.UseSharedWindow(selected.Handle, selected.Title);
        correctionToggle.Enabled = true;
        foreach (Button tab in tabs.Take(3)) tab.Enabled = true;
        foreach (string id in new[] { "fov", "auto-fit" })
        {
            if (id == "fov") PopulatePlugin(id, fovModuleHost, "FOV 보정", "FOV 기능은 외부 모듈로 추가할 수 있습니다.");
            else PopulatePlugin(id, autoFitModuleHost, "자동맞춤", "자동맞춤 기능은 외부 모듈로 연결할 수 있습니다.");
        }
        ApplyColorSettings();
        UpdateCorrectionToggle();
    }

    private void ToggleAllCorrections()
    {
        bool anyEnabled = calm.IsFilterEnabled || mouse.IsActive ||
            modules.Values.OfType<IControlCenterCorrectionModule>().Any(module => module.IsEnabled);
        SetAllCorrections(!anyEnabled);
    }

    private void SetAllCorrections(bool enabled)
    {
        calm.SetFilterEnabled(enabled);
        mouse.SetCorrectionActive(enabled);
        foreach (var module in modules.Values.OfType<IControlCenterCorrectionModule>()) module.SetEnabled(enabled);
        UpdateFilterButton();
        UpdateMouseButton();
        UpdateCorrectionToggle();
    }

    private void UpdateCorrectionToggle()
    {
        bool anyEnabled = calm.IsFilterEnabled || mouse.IsActive ||
            modules.Values.OfType<IControlCenterCorrectionModule>().Any(module => module.IsEnabled);
        correctionToggle.Text = anyEnabled ? "모두 끄기" : "모두 켜기";
    }

    private void ApplyColorSettings() => calm.SetIntegratedOptions(brightnessStrength.Value, (int)darkThreshold.Value, colorMode.SelectedIndex, referencePoint.Checked);

    private void UpdateFilterButton()
    {
        colorFilterButton.Text = calm.IsFilterEnabled ? "보정 끄기" : "보정 켜기";
        filterStatus.Text = calm.IsFilterEnabled ? "● 화면 보정 중" : "꺼짐";
        filterStatus.ForeColor = calm.IsFilterEnabled ? Color.FromArgb(132, 225, 177) : TextMuted;
    }

    private void UpdateMouseButton()
    {
        mouseToggleButton.Text = mouse.IsActive ? "마우스 보정 중지" : "마우스 보정 시작";
        mouseRightTestButton.Enabled = mouse.IsActive;
        mouseSpeedValue.Text = $"{mouse.MaximumSpeed:N0} counts/s";
    }

    private void RefreshStatus()
    {
        UpdateFilterButton();
        UpdateMouseButton();
        UpdateCorrectionToggle();
        recordStatus.Text = recorder.RecordingStatus;
        recordStart.Enabled = !recorder.IsRecording;
        recordPause.Enabled = recorder.IsRecording;
        recordStop.Enabled = recorder.IsRecording;
        recordPause.Text = recorder.IsPaused ? "계속" : "일시정지";
        cursorCapture.Enabled = !recorder.IsRecording;
        recorder.IncludeCursor = cursorCapture.Checked;
    }

    private void OpenTab(int index)
    {
        if (index < 0 || index > 3 || (index < 3 && targetPicker.SelectedItem is not WindowChoice)) return;
        if (drawerOpen && selectedTab == index) { CollapseDrawer(); return; }
        selectedTab = index;
        drawerOpen = true;
        drawer.Visible = true;
        for (int i = 0; i < pages.Length; i++) pages[i].Visible = i == index;
        for (int i = 0; i < tabs.Length; i++)
        {
            tabs[i].BackColor = i == index ? Color.FromArgb(63, 100, 153) : Color.FromArgb(66, 83, 110);
            tabs[i].ForeColor = i == index ? Color.White : (i < 3 && !tabs[i].Enabled ? Color.FromArgb(117, 133, 157) : TextMain);
        }
        ResizeDocked(new Size(510, large ? ExpandedHeight() : 650));
    }

    private void CollapseDrawer()
    {
        drawerOpen = false;
        drawer.Visible = false;
        ResizeDocked(new Size(474, 150));
    }

    private void ToggleExpanded()
    {
        large = !large;
        if (!drawerOpen) OpenTab(targetPicker.SelectedItem is WindowChoice ? Math.Max(selectedTab, 0) : 3);
        ResizeDocked(new Size(large ? 650 : 510, large ? ExpandedHeight() : 650));
    }

    private static int ExpandedHeight() => Math.Max(500, Screen.PrimaryScreen?.WorkingArea.Height - 30 ?? 760);

    private void ResizeDocked(Size size)
    {
        var area = Screen.FromPoint(Location).WorkingArea;
        ClientSize = size;
        Location = new Point(Math.Max(area.Left + 8, area.Right - Width - 14), area.Top + 14);
        UpdateRoundedRegion();
    }

    private void DockToTopRight()
    {
        var area = Screen.FromPoint(Cursor.Position).WorkingArea;
        Location = new Point(area.Right - Width - 14, area.Top + 14);
        UpdateRoundedRegion();
    }

    private void BeginDrag(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left || sender is Button) return;
        dragging = true;
        dragStart = Cursor.Position;
        formStart = Location;
    }

    private void ContinueDrag(object? sender, MouseEventArgs e)
    {
        if (!dragging) return;
        Point now = Cursor.Position;
        Location = new Point(formStart.X + now.X - dragStart.X, formStart.Y + now.Y - dragStart.Y);
    }

    private void UpdateRoundedRegion()
    {
        if (Width <= 0 || Height <= 0) return;
        using var path = new System.Drawing.Drawing2D.GraphicsPath();
        const int d = 18;
        path.AddArc(0, 0, d, d, 180, 90);
        path.AddArc(Width - d - 1, 0, d, d, 270, 90);
        path.AddArc(Width - d - 1, Height - d - 1, d, d, 0, 90);
        path.AddArc(0, Height - d - 1, d, d, 90, 90);
        path.CloseFigure();
        Region = new Region(path);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var pen = new Pen(Color.FromArgb(128, 151, 184, 219), 1F);
        e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
    }

    private static Button ChromeButton(string text, string accessibleName)
    {
        var button = new Button { Text = text, AccessibleName = accessibleName, Dock = DockStyle.Fill, FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(40, 52, 74), ForeColor = TextMain, Font = new Font("Segoe UI", 12F), Margin = new Padding(1, 6, 1, 6), Cursor = Cursors.Hand };
        button.FlatAppearance.BorderSize = 0;
        button.FlatAppearance.MouseOverBackColor = Color.FromArgb(72, 91, 121);
        return button;
    }

    private static Button AccentButton(string text)
    {
        var button = new Button { Text = text, AutoSize = true, Height = 32, FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(68, 119, 191), ForeColor = Color.White, Font = new Font("Segoe UI", 8.7F, FontStyle.Bold), Cursor = Cursors.Hand, Padding = new Padding(12, 0, 12, 0) };
        button.FlatAppearance.BorderSize = 0;
        button.FlatAppearance.MouseOverBackColor = Color.FromArgb(83, 140, 216);
        return button;
    }

    private static Button QuietButton(string text)
    {
        var button = new Button { Text = text, AutoSize = true, Height = 32, FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(57, 72, 98), ForeColor = TextMain, Font = new Font("Segoe UI", 8.5F), Cursor = Cursors.Hand, Padding = new Padding(10, 0, 10, 0) };
        button.FlatAppearance.BorderSize = 0;
        button.FlatAppearance.MouseOverBackColor = Color.FromArgb(76, 95, 126);
        return button;
    }

    private static GlassPanel NewCard(int width, int height) => new() { Width = width, Height = height, BackColor = Card, Padding = new Padding(12), Margin = new Padding(2, 5, 2, 8) };

    private static Label CardTitle(string text) => new() { Text = text, AutoSize = true, ForeColor = TextMain, Font = new Font("Segoe UI", 9.5F, FontStyle.Bold), Location = new Point(14, 12), BackColor = Color.Transparent };

    private static Control SectionTitle(string title, string subtitle)
    {
        var panel = new Panel { Width = 430, Height = 42, BackColor = Color.Transparent, Margin = new Padding(3, 3, 3, 1) };
        panel.Controls.Add(new Label { Text = title, AutoSize = true, ForeColor = TextMain, Font = new Font("Segoe UI", 10F, FontStyle.Bold), Location = new Point(2, 0), BackColor = Color.Transparent });
        panel.Controls.Add(new Label { Text = subtitle, AutoSize = true, ForeColor = TextMuted, Font = new Font("Segoe UI", 8F), Location = new Point(3, 22), BackColor = Color.Transparent });
        return panel;
    }

    private static void AddRow(Control card, string label, Control control, int top)
    {
        card.Controls.Add(new Label { Text = label, AutoSize = true, ForeColor = TextMain, Font = new Font("Segoe UI", 8.3F), Location = new Point(16, top + 5), BackColor = Color.Transparent });
        control.Location = new Point(153, top);
        card.Controls.Add(control);
    }

    private static void OpenDataFolder(object? sender, EventArgs e)
    {
        string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MotionSicknessDetector");
        Directory.CreateDirectory(path);
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = true });
    }

    private static void OpenVideoFolder(object? sender, EventArgs e)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "WindowRecorder", "WindowRecorder.csproj"))) directory = directory.Parent;
        string? path = directory is null ? null : Path.Combine(directory.FullName, "test-videos");
        if (path is not null && Directory.Exists(path)) System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = true });
    }

}

internal sealed class GlassPanel : Panel
{
    public GlassPanel() => SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        using var brush = new SolidBrush(BackColor);
        e.Graphics.FillRectangle(brush, ClientRectangle);
    }
}
