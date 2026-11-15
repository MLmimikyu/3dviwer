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
    // Gulim is installed on Windows and keeps Korean glyphs crisp at pixel-style sizes.
    private const string UiFont = "Gulim";
    private static readonly Color Card = Color.FromArgb(27, 39, 61);
    private static readonly Color PixelBorder = Color.FromArgb(76, 104, 145);
    private static readonly Color TransparentSurface = Color.FromArgb(1, 2, 3);
    private static readonly Color TextMain = Color.FromArgb(245, 248, 255);
    private static readonly Color TextMuted = Color.FromArgb(198, 211, 231);
    private static readonly Color Accent = Color.FromArgb(111, 245, 204);

    private readonly TableLayoutPanel shell = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(1), Margin = Padding.Empty };
    private readonly ComboBox targetPicker = new() { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, IntegralHeight = false, Font = new Font(UiFont, 10.5F) };
    private readonly Label targetMessage = new() { AutoSize = true, ForeColor = TextMuted, Font = new Font(UiFont, 9.5F) };
    private readonly Button refreshButton = new() { Text = "↻", Width = 34, Height = 32, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand };
    private readonly Button correctionToggle = new() { Text = "전체 ON", Width = 146, Height = 32, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand, Enabled = false, UseVisualStyleBackColor = false, AccessibleName = "모든 보정 켜기", TextAlign = ContentAlignment.MiddleCenter, Margin = Padding.Empty, Padding = Padding.Empty };
    private readonly Button[] tabs = new Button[4];
    private readonly Panel drawer = new() { Dock = DockStyle.Fill, BackColor = TransparentSurface, Visible = false, Margin = Padding.Empty };
    private readonly Panel[] pages = new Panel[4];
    private readonly FlowLayoutPanel correctionContent = new() { Dock = DockStyle.Fill, AutoScroll = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Color.Transparent };
    private readonly List<AccordionSection> integratedSections = new();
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
    private readonly List<string> moduleLoadIssues = new();
    private readonly TrackBar brightnessStrength = new() { Minimum = 0, Maximum = 100, Value = 55, TickFrequency = 10, Width = 230 };
    private readonly NumericUpDown darkThreshold = new() { Minimum = 20, Maximum = 140, Value = 75, Width = 82 };
    private readonly ComboBox colorMode = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 240 };
    private readonly CheckBox referencePoint = new() { Text = "중앙 기준점 표시", Checked = true, AutoSize = true, ForeColor = TextMain, BackColor = Color.Transparent };
    private readonly Button colorFilterButton;
    private readonly Label filterStatus = new() { AutoSize = true, ForeColor = TextMuted };
    private readonly TrackBar mouseSpeedSlider = new() { Minimum = 50, Maximum = 20000, Value = 5000, TickFrequency = 1000, Width = 380 };
    private readonly NumericUpDown mouseSpeed = new() { Minimum = 50, Maximum = 20000, Value = 5000, Increment = 250, Width = 80 };
    private readonly Label mouseSpeedValue = new() { AutoSize = true, ForeColor = Accent, Font = new Font(UiFont, 12F, FontStyle.Bold) };
    private readonly TrackBar mouseSmoothing = new() { Minimum = 0, Maximum = 100, Value = 0, TickFrequency = 10, Width = 380 };
    private readonly Label mouseSmoothingValue = new() { AutoSize = true, ForeColor = TextMuted, Font = new Font(UiFont, 10.5F) };
    private readonly Button mouseToggleButton;
    private readonly Button mouseRightTestButton;
    private readonly CheckBox cursorCapture = new() { Text = "마우스 커서 포함", Checked = true, AutoSize = true, ForeColor = TextMain, BackColor = Color.Transparent };
    private readonly Button recordStart = null!;
    private readonly Button recordPause = null!;
    private readonly Button recordStop = null!;
    private readonly Label recordStatus = new() { AutoSize = true, ForeColor = TextMuted };
    private readonly System.Windows.Forms.Timer stateTimer = new() { Interval = 400 };
    private readonly System.Windows.Forms.Timer drawerAnimationTimer = new() { Interval = 15 };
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
    private bool revealingSectionsSequentially;
    private int revealSectionIndex;
    private AccordionSection? accordionAnimationTarget;
    private int accordionAnimationTargetHeight;

    private const int AccordionHeaderHeight = 50;
    private const int AccordionAnimationStep = 24;

    public MainForm()
    {
        Text = "Motion Sickness Detector";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = true;
        TopMost = true;
        TransparencyKey = TransparentSurface;
        Opacity = 1.0;
        Font = new Font(UiFont, 11F);
        BackColor = TransparentSurface;
        ClientSize = new Size(550, 172);
        MinimumSize = new Size(530, 172);
        MaximumSize = new Size(720, 1100);
        SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer, true);

        colorMode.Items.AddRange(["자동 균형", "어두운 장면 밝힘", "블루라이트 감소", "따뜻한 색상 고정"]);
        colorMode.SelectedIndex = 0;
        colorFilterButton = AccentButton("보정 켜기");
        mouseToggleButton = AccentButton("마우스 보정 시작");
        mouseRightTestButton = QuietButton("오른쪽 1초 테스트");
        recordStart = AccentButton("● 녹화 시작");
        recordPause = QuietButton("일시정지");
        recordStop = QuietButton("■ 녹화 정지");

        shell.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
        shell.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        shell.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        shell.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        shell.BackColor = TransparentSurface;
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
        PopulatePlugin("fov", fovModuleHost, "FOV 보정", "미완성 기능입니다. 담당 개발자가 구현한 뒤 이 영역에 연결됩니다.");
        PopulatePlugin("auto-fit", autoFitModuleHost, "자동맞춤", "미완성 기능입니다. 담당 개발자가 구현한 뒤 이 영역에 연결됩니다.");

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
            mouse.SetMaximumSpeed((int)mouseSpeed.Value);
            mouseSpeedSlider.Value = (int)mouseSpeed.Value;
        };
        mouseSpeedSlider.ValueChanged += (_, _) => mouseSpeed.Value = mouseSpeedSlider.Value;
        mouseSmoothing.ValueChanged += (_, _) =>
        {
            mouse.SetSmoothing(mouseSmoothing.Value);
            mouseSmoothingValue.Text = $"{mouseSmoothing.Value}%";
        };
        mouseToggleButton.Click += (_, _) =>
        {
            mouse.SetCorrectionActive(!mouse.IsActive);
            UpdateMouseButton();
        };
        mouseRightTestButton.Click += (_, _) => mouse.StartRightwardDiagnostic();
        drawerAnimationTimer.Tick += AnimateDrawerSections;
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
            mouse.SetMaximumSpeed((int)mouseSpeed.Value);
            mouse.SetSmoothing(mouseSmoothing.Value);
        };
        Activated += (_, _) =>
        {
            if (WindowState != FormWindowState.Minimized) TopMost = true;
        };
        FormClosing += (_, e) =>
        {
            if (!recorder.ConfirmShutdown()) { e.Cancel = true; return; }
            stateTimer.Stop();
            drawerAnimationTimer.Stop();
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
        var mark = new Label { Text = "M", Dock = DockStyle.Fill, ForeColor = Color.FromArgb(13, 25, 39), BackColor = Accent, Font = new Font(UiFont, 13F, FontStyle.Bold), TextAlign = ContentAlignment.MiddleCenter, Margin = new Padding(0, 8, 0, 8) };
        var title = new Label { Text = "MOTION SICKNESS", Dock = DockStyle.Fill, ForeColor = TextMain, Font = new Font(UiFont, 10F, FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(10, 0, 0, 0), Cursor = Cursors.SizeAll };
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
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 20));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        targetMessage.Text = "먼저 사용할 창을 선택하세요";
        targetPicker.BackColor = Color.FromArgb(244, 247, 252);
        targetPicker.ForeColor = Color.FromArgb(30, 42, 63);
        refreshButton.FlatAppearance.BorderSize = 2;
        refreshButton.FlatAppearance.BorderColor = PixelBorder;
        refreshButton.BackColor = Color.FromArgb(37, 56, 82);
        refreshButton.ForeColor = TextMain;
        correctionToggle.FlatAppearance.BorderSize = 2;
        correctionToggle.FlatAppearance.BorderColor = Accent;
        correctionToggle.BackColor = Color.FromArgb(34, 82, 78);
        correctionToggle.ForeColor = Color.White;
        correctionToggle.Font = new Font(UiFont, 10.5F, FontStyle.Bold);
        correctionToggle.FlatAppearance.MouseOverBackColor = Color.FromArgb(45, 108, 97);
        layout.Controls.Add(targetMessage, 0, 0);
        layout.SetColumnSpan(targetMessage, 4);
        layout.Controls.Add(new Label { Text = "대상 창", Dock = DockStyle.Fill, ForeColor = TextMain, Font = new Font(UiFont, 10F, FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft }, 0, 1);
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
            var button = new Button { Text = labels[i], Dock = DockStyle.Fill, FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(32, 47, 70), ForeColor = i == 3 ? TextMain : Color.FromArgb(143, 161, 190), Font = new Font(UiFont, 10F, FontStyle.Bold), Margin = new Padding(2, 1, 2, 1), Enabled = i == 3, Cursor = Cursors.Hand };
            button.UseVisualStyleBackColor = false;
            button.FlatAppearance.BorderSize = 2;
            button.FlatAppearance.BorderColor = PixelBorder;
            button.FlatAppearance.MouseOverBackColor = Color.FromArgb(47, 69, 101);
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

        var mouseCard = NewCard(430, 262);
        var mouseLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 7,
            BackColor = Color.Transparent,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        mouseLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
        mouseLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
        foreach (int height in new[] { 26, 30, 48, 26, 48, 20, 40 })
            mouseLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, height));

        var mouseTitle = CardTitle("마우스 절대 속도 제한");
        mouseLayout.Controls.Add(mouseTitle, 0, 0);
        mouseLayout.SetColumnSpan(mouseTitle, 2);

        var speedLabel = new Label
        {
            Text = "절대 속도 상한",
            AutoSize = true,
            ForeColor = TextMain,
            Anchor = AnchorStyles.Left,
            Margin = Padding.Empty
        };
        mouseLayout.Controls.Add(speedLabel, 0, 1);

        var speedInputRow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Color.Transparent,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        mouseSpeed.Margin = new Padding(0, 2, 4, 0);
        speedInputRow.Controls.Add(mouseSpeed);
        speedInputRow.Controls.Add(new Label
        {
            Text = "counts/s",
            AutoSize = true,
            ForeColor = TextMuted,
            Margin = new Padding(0, 5, 0, 0)
        });
        mouseLayout.Controls.Add(speedInputRow, 1, 1);

        mouseSpeedSlider.Dock = DockStyle.Fill;
        mouseSpeedSlider.Margin = new Padding(0, 0, 0, 2);
        mouseLayout.Controls.Add(mouseSpeedSlider, 0, 2);
        mouseLayout.SetColumnSpan(mouseSpeedSlider, 2);

        var smoothingLabel = new Label
        {
            Text = "부드러움",
            AutoSize = true,
            ForeColor = TextMain,
            Anchor = AnchorStyles.Left,
            Margin = Padding.Empty
        };
        mouseLayout.Controls.Add(smoothingLabel, 0, 3);
        mouseSmoothingValue.Dock = DockStyle.Fill;
        mouseSmoothingValue.TextAlign = ContentAlignment.MiddleRight;
        mouseSmoothingValue.Margin = new Padding(0, 0, 3, 0);
        mouseLayout.Controls.Add(mouseSmoothingValue, 1, 3);

        mouseSmoothing.Dock = DockStyle.Fill;
        mouseSmoothing.Margin = new Padding(0, 0, 0, 2);
        mouseLayout.Controls.Add(mouseSmoothing, 0, 4);
        mouseLayout.SetColumnSpan(mouseSmoothing, 2);

        mouseSpeedValue.Text = string.Empty;
        mouseSpeedValue.ForeColor = Color.OrangeRed;
        mouseSpeedValue.Dock = DockStyle.Fill;
        mouseSpeedValue.TextAlign = ContentAlignment.MiddleLeft;
        mouseSpeedValue.Margin = Padding.Empty;
        mouseLayout.Controls.Add(mouseSpeedValue, 0, 5);
        mouseLayout.SetColumnSpan(mouseSpeedValue, 2);

        var mouseButtons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Color.Transparent,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        mouseToggleButton.Margin = new Padding(0, 1, 8, 0);
        mouseRightTestButton.Margin = new Padding(0, 1, 0, 0);
        mouseRightTestButton.Enabled = false;
        mouseButtons.Controls.Add(mouseToggleButton);
        mouseButtons.Controls.Add(mouseRightTestButton);
        mouseLayout.Controls.Add(mouseButtons, 0, 6);
        mouseLayout.SetColumnSpan(mouseButtons, 2);
        mouseCard.Controls.Add(mouseLayout);

        var fovCard = NewCard(430, 130);
        fovCard.Controls.Add(fovModuleHost);

        correctionContent.Padding = new Padding(8, 8, 8, 12);
        correctionContent.Controls.Add(CreateAccordionSection("화면 보정", brightnessCard));
        correctionContent.Controls.Add(CreateAccordionSection("마우스 보정", mouseCard));
        correctionContent.Controls.Add(CreateAccordionSection("FOV", fovCard));
        pages[0].Controls.Add(correctionContent);
    }

    private Control CreateAccordionSection(string title, Control content)
    {
        var section = new Panel
        {
            Width = 450,
            Height = AccordionHeaderHeight + content.Height,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 4, 0, 4)
        };
        var body = new Panel
        {
            Location = new Point(0, AccordionHeaderHeight),
            Size = new Size(450, content.Height),
            BackColor = Color.Transparent
        };
        content.Dock = DockStyle.Fill;
        body.Controls.Add(content);

        var header = new Button
        {
            Location = Point.Empty,
            Size = new Size(450, AccordionHeaderHeight),
            Text = $"▾    {title}",
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(14, 0, 8, 0),
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(49, 67, 96),
            ForeColor = TextMain,
            Font = new Font(UiFont, 11.5F, FontStyle.Bold),
            UseVisualStyleBackColor = false,
            Cursor = Cursors.Hand,
            Margin = Padding.Empty
        };
        header.FlatAppearance.BorderSize = 2;
        header.FlatAppearance.BorderColor = PixelBorder;
        header.FlatAppearance.MouseOverBackColor = Color.FromArgb(65, 91, 132);

        section.Controls.Add(body);
        section.Controls.Add(header);
        var item = new AccordionSection(title, section, body, header, AccordionHeaderHeight + content.Height);
        integratedSections.Add(item);
        header.Click += (_, _) => ToggleAccordionSection(item);
        return section;
    }

    private void BeginIntegratedReveal()
    {
        drawerAnimationTimer.Stop();
        accordionAnimationTarget = null;
        revealingSectionsSequentially = true;
        revealSectionIndex = 0;
        correctionContent.AutoScrollPosition = Point.Empty;
        foreach (AccordionSection section in integratedSections)
        {
            section.IsExpanded = true;
            section.Body.Visible = true;
            section.Root.Height = 0;
            UpdateAccordionHeader(section);
        }
        drawerAnimationTimer.Start();
    }

    private void ToggleAccordionSection(AccordionSection section)
    {
        if (revealingSectionsSequentially)
        {
            drawerAnimationTimer.Stop();
            revealingSectionsSequentially = false;
            foreach (AccordionSection item in integratedSections)
                SetAccordionSectionHeight(item, item.IsExpanded ? item.ExpandedHeight : AccordionHeaderHeight);
        }

        if (accordionAnimationTarget is not null)
        {
            SetAccordionSectionHeight(
                accordionAnimationTarget,
                accordionAnimationTarget.IsExpanded ? accordionAnimationTarget.ExpandedHeight : AccordionHeaderHeight);
            accordionAnimationTarget = null;
            drawerAnimationTimer.Stop();
        }

        section.IsExpanded = !section.IsExpanded;
        section.Body.Visible = true;
        accordionAnimationTarget = section;
        accordionAnimationTargetHeight = section.IsExpanded ? section.ExpandedHeight : AccordionHeaderHeight;
        UpdateAccordionHeader(section);
        drawerAnimationTimer.Start();
    }

    private void AnimateDrawerSections(object? sender, EventArgs e)
    {
        if (revealingSectionsSequentially)
        {
            if (revealSectionIndex >= integratedSections.Count)
            {
                revealingSectionsSequentially = false;
                drawerAnimationTimer.Stop();
                return;
            }

            AccordionSection section = integratedSections[revealSectionIndex];
            section.Root.Height = Math.Min(section.Root.Height + AccordionAnimationStep, section.ExpandedHeight);
            if (section.Root.Height >= section.ExpandedHeight) revealSectionIndex++;
            return;
        }

        if (accordionAnimationTarget is not { } target)
        {
            drawerAnimationTimer.Stop();
            return;
        }

        int difference = accordionAnimationTargetHeight - target.Root.Height;
        if (Math.Abs(difference) <= AccordionAnimationStep)
            target.Root.Height = accordionAnimationTargetHeight;
        else
            target.Root.Height += Math.Sign(difference) * AccordionAnimationStep;

        if (target.Root.Height != accordionAnimationTargetHeight) return;
        if (!target.IsExpanded) target.Body.Visible = false;
        accordionAnimationTarget = null;
        drawerAnimationTimer.Stop();
    }

    private static void SetAccordionSectionHeight(AccordionSection section, int height)
    {
        section.Root.Height = height;
        section.Body.Visible = section.IsExpanded;
    }

    private static void UpdateAccordionHeader(AccordionSection section)
    {
        section.Header.Text = $"{(section.IsExpanded ? "▾" : "▸")}    {section.Title}";
        section.Header.BackColor = section.IsExpanded
            ? Color.FromArgb(54, 77, 112)
            : Color.FromArgb(43, 58, 82);
        section.Header.FlatAppearance.BorderColor = section.IsExpanded ? Accent : PixelBorder;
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
                return;
            }
            catch (Exception exception)
            {
                statusText = "모듈 연결 오류";
                detailsText = $"{module.DisplayName} 화면을 만들지 못했습니다.\n{exception.GetBaseException().Message}";
            }
        }
        else if (moduleLoadIssues.Count > 0)
        {
            detailsText += $"\nDLL 로드 확인: {moduleLoadIssues[0]}";
        }
        var status = new Label { Text = statusText, AutoSize = true, ForeColor = statusText.StartsWith("모듈", StringComparison.Ordinal) ? Color.FromArgb(255, 145, 125) : Accent, Font = new Font(UiFont, 10F, FontStyle.Bold), Location = new Point(14, 13) };
        var titleLabel = new Label { Text = title, AutoSize = true, ForeColor = TextMain, Font = new Font(UiFont, 12F, FontStyle.Bold), Location = new Point(14, 38) };
        var details = new Label { Text = detailsText, AutoSize = true, MaximumSize = new Size(405, 0), ForeColor = TextMuted, Font = new Font(UiFont, 10F), Location = new Point(14, 70) };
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
            SetFeatureTabsEnabled(false);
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
        SetFeatureTabsEnabled(true);
        foreach (string id in new[] { "fov", "auto-fit" })
        {
            if (id == "fov") PopulatePlugin(id, fovModuleHost, "FOV 보정", "미완성 기능입니다. 담당 개발자가 구현한 뒤 이 영역에 연결됩니다.");
            else PopulatePlugin(id, autoFitModuleHost, "자동맞춤", "미완성 기능입니다. 담당 개발자가 구현한 뒤 이 영역에 연결됩니다.");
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
        bool hasTarget = targetPicker.SelectedItem is WindowChoice;
        correctionToggle.Enabled = hasTarget;
        correctionToggle.Text = anyEnabled ? "전체 OFF" : "전체 ON";
        correctionToggle.AccessibleName = anyEnabled ? "모든 보정 끄기" : "모든 보정 켜기";
        correctionToggle.BackColor = !hasTarget
            ? Color.FromArgb(39, 45, 57)
            : anyEnabled ? Color.FromArgb(34, 82, 78) : Color.FromArgb(32, 47, 70);
        correctionToggle.ForeColor = Color.White;
        correctionToggle.FlatAppearance.BorderColor = hasTarget ? Accent : PixelBorder;
    }

    private void SetFeatureTabsEnabled(bool enabled)
    {
        foreach (Button tab in tabs.Take(3))
        {
            tab.Enabled = enabled;
            tab.UseVisualStyleBackColor = false;
            tab.BackColor = enabled ? Color.FromArgb(32, 47, 70) : Color.FromArgb(24, 34, 51);
            tab.ForeColor = enabled ? TextMuted : Color.FromArgb(117, 133, 157);
            tab.FlatAppearance.BorderColor = enabled ? PixelBorder : Color.FromArgb(52, 62, 80);
        }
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
        mouseSpeedValue.Text = mouse.OutputFailed
            ? "입력 전송 실패"
            : string.Empty;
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
        drawerAnimationTimer.Stop();
        revealingSectionsSequentially = false;
        accordionAnimationTarget = null;
        selectedTab = index;
        drawerOpen = true;
        drawer.Visible = true;
        Opacity = 1.0;
        for (int i = 0; i < pages.Length; i++) pages[i].Visible = i == index;
        for (int i = 0; i < tabs.Length; i++)
        {
            tabs[i].BackColor = i == index ? Color.FromArgb(37, 80, 78) : Color.FromArgb(32, 47, 70);
            tabs[i].ForeColor = i == index ? TextMain : (i < 3 && !tabs[i].Enabled ? Color.FromArgb(117, 133, 157) : TextMuted);
            tabs[i].FlatAppearance.BorderColor = i == index ? Accent : PixelBorder;
        }
        ResizeDocked(new Size(550, GetDrawerHeight(index)));
        if (index == 0) BeginIntegratedReveal();
    }

    private void CollapseDrawer()
    {
        drawerAnimationTimer.Stop();
        revealingSectionsSequentially = false;
        accordionAnimationTarget = null;
        foreach (AccordionSection section in integratedSections)
        {
            section.IsExpanded = false;
            section.Body.Visible = false;
            section.Root.Height = AccordionHeaderHeight;
            UpdateAccordionHeader(section);
        }
        drawerOpen = false;
        drawer.Visible = false;
        Opacity = 1.0;
        ResizeDocked(new Size(550, 172));
    }

    private void ToggleExpanded()
    {
        large = !large;
        if (!drawerOpen)
        {
            OpenTab(targetPicker.SelectedItem is WindowChoice ? Math.Max(selectedTab, 0) : 3);
            return;
        }
        ResizeDocked(new Size(550, GetDrawerHeight(selectedTab)));
    }

    private int GetDrawerHeight(int tabIndex)
    {
        if (large) return ExpandedHeight();
        return tabIndex == 0 ? Math.Min(1000, ExpandedHeight()) : 650;
    }

    private static int ExpandedHeight() => Math.Max(500, Screen.PrimaryScreen?.WorkingArea.Height - 30 ?? 760);

    private void ResizeDocked(Size size)
    {
        var area = Screen.FromPoint(Location).WorkingArea;
        ClientSize = new Size(550, Math.Min(size.Height, area.Height - 14));
        Location = new Point(Math.Max(area.Left + 8, area.Right - Width - 14), area.Top + 14);
    }

    private void DockToTopRight()
    {
        var area = Screen.FromPoint(Cursor.Position).WorkingArea;
        Location = new Point(area.Right - Width - 14, area.Top + 14);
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

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
    }

    private static Button ChromeButton(string text, string accessibleName)
    {
        var button = new Button { Text = text, AccessibleName = accessibleName, Dock = DockStyle.Fill, FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(25, 37, 58), ForeColor = TextMain, Font = new Font(UiFont, 13F), Margin = new Padding(1, 6, 1, 6), Cursor = Cursors.Hand };
        button.FlatAppearance.BorderSize = 2;
        button.FlatAppearance.BorderColor = PixelBorder;
        button.FlatAppearance.MouseOverBackColor = Color.FromArgb(47, 69, 101);
        return button;
    }

    private static Button AccentButton(string text)
    {
        var button = new Button { Text = text, AutoSize = true, Height = 36, FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(34, 82, 78), ForeColor = Color.White, Font = new Font(UiFont, 10.2F, FontStyle.Bold), Cursor = Cursors.Hand, Padding = new Padding(12, 0, 12, 0) };
        button.FlatAppearance.BorderSize = 2;
        button.FlatAppearance.BorderColor = Accent;
        button.FlatAppearance.MouseOverBackColor = Color.FromArgb(45, 108, 97);
        return button;
    }

    private static Button QuietButton(string text)
    {
        var button = new Button { Text = text, AutoSize = true, Height = 36, FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(34, 47, 70), ForeColor = TextMain, Font = new Font(UiFont, 10F), Cursor = Cursors.Hand, Padding = new Padding(10, 0, 10, 0) };
        button.FlatAppearance.BorderSize = 1;
        button.FlatAppearance.BorderColor = PixelBorder;
        button.FlatAppearance.MouseOverBackColor = Color.FromArgb(47, 69, 101);
        return button;
    }

    private static GlassPanel NewCard(int width, int height) => new() { Width = width, Height = height, BackColor = Card, Padding = new Padding(12), Margin = new Padding(2, 5, 2, 8) };

    private static Label CardTitle(string text) => new() { Text = text, AutoSize = true, ForeColor = Accent, Font = new Font(UiFont, 11.5F, FontStyle.Bold), Location = new Point(14, 12), BackColor = Color.Transparent };

    private static Control SectionTitle(string title, string subtitle)
    {
        var panel = new Panel { Width = 430, Height = 46, BackColor = Color.Transparent, Margin = new Padding(3, 3, 3, 1) };
        panel.Controls.Add(new Label { Text = title, AutoSize = true, ForeColor = TextMain, Font = new Font(UiFont, 11.5F, FontStyle.Bold), Location = new Point(2, 0), BackColor = Color.Transparent });
        panel.Controls.Add(new Label { Text = subtitle, AutoSize = true, ForeColor = TextMuted, Font = new Font(UiFont, 9.5F), Location = new Point(3, 24), BackColor = Color.Transparent });
        return panel;
    }

    private static void AddRow(Control card, string label, Control control, int top)
    {
        card.Controls.Add(new Label { Text = label, AutoSize = true, ForeColor = TextMain, Font = new Font(UiFont, 10.5F), Location = new Point(16, top + 5), BackColor = Color.Transparent });
        control.Location = new Point(153, top);
        card.Controls.Add(control);
    }

    private void OpenDataFolder(object? sender, EventArgs e)
    {
        string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MotionSicknessDetector");
        Directory.CreateDirectory(path);
        OpenFolder(path);
    }

    private void OpenVideoFolder(object? sender, EventArgs e)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "WindowRecorder", "WindowRecorder.csproj"))) directory = directory.Parent;
        string? path = directory is null ? null : Path.Combine(directory.FullName, "test-videos");
        if (path is null || !Directory.Exists(path))
        {
            MessageBox.Show(this, "테스트 영상 폴더를 찾을 수 없습니다.", "폴더 열기", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        OpenFolder(path);
    }

    private void OpenFolder(string path)
    {
        try
        {
            TopMost = false;
            WindowState = FormWindowState.Minimized;
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            WindowState = FormWindowState.Normal;
            TopMost = true;
            MessageBox.Show(this, $"폴더를 열지 못했습니다.\n{ex.Message}", "폴더 열기", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private sealed class AccordionSection
    {
        public string Title { get; }
        public Panel Root { get; }
        public Panel Body { get; }
        public Button Header { get; }
        public int ExpandedHeight { get; }
        public bool IsExpanded { get; set; }

        public AccordionSection(string title, Panel root, Panel body, Button header, int expandedHeight)
        {
            Title = title;
            Root = root;
            Body = body;
            Header = header;
            ExpandedHeight = expandedHeight;
        }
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

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (Width < 8 || Height < 8) return;

        using var edge = new Pen(Color.FromArgb(76, 104, 145), 2F);
        using var accent = new SolidBrush(Color.FromArgb(111, 245, 204));
        e.Graphics.DrawRectangle(edge, 1, 1, Width - 3, Height - 3);
        e.Graphics.FillRectangle(accent, 1, 1, 6, 4);
        e.Graphics.FillRectangle(accent, Width - 7, Height - 5, 6, 4);
    }
}
