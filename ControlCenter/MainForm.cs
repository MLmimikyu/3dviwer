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
    private static readonly Color MainPanelSurface = Color.FromArgb(16, 27, 45);
    private static readonly Color Card = Color.FromArgb(27, 41, 63);
    private static readonly Color TransparentSurface = Color.FromArgb(1, 2, 3);
    private static readonly Color TextMain = Color.FromArgb(223, 235, 249);
    private static readonly Color TextMuted = Color.FromArgb(159, 179, 204);
    private static readonly Color Accent = Color.FromArgb(79, 231, 194);
    private static readonly Font BodyFont = new(UiFont, 10.5F);
    private static readonly Font CardTitleFont = new(UiFont, 11.5F, FontStyle.Bold);

    private readonly TableLayoutPanel shell = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = Padding.Empty, Margin = Padding.Empty };
    private readonly ComboBox targetPicker = new() { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, IntegralHeight = false, Font = new Font(UiFont, 10.5F) };
    private readonly Label targetMessage = new() { AutoSize = true, ForeColor = TextMuted, Font = new Font(UiFont, 9.5F) };
    private readonly Button refreshButton = new() { Text = "↻", Width = 34, Height = 32, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand };
    private readonly Button correctionToggle = new() { Text = "전체 ON", Width = 146, Height = 32, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand, Enabled = false, UseVisualStyleBackColor = false, AccessibleName = "모든 보정 켜기", TextAlign = ContentAlignment.MiddleCenter, Margin = Padding.Empty, Padding = Padding.Empty };
    private readonly Button[] tabs = new Button[4];
    private readonly Panel drawer = new() { Dock = DockStyle.Fill, BackColor = TransparentSurface, Visible = false, Margin = Padding.Empty };
    private readonly Form drawerPopup = new() { FormBorderStyle = FormBorderStyle.None, StartPosition = FormStartPosition.Manual, ShowInTaskbar = false, BackColor = TransparentSurface, TransparencyKey = TransparentSurface, TopMost = true };
    private readonly Panel[] pages = new Panel[4];
    private readonly FlowLayoutPanel correctionContent = new() { Dock = DockStyle.Fill, AutoScroll = false, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Color.Transparent };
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
    private readonly TrackBar brightnessStrength = new() { Minimum = 0, Maximum = 100, Value = 55, TickFrequency = 100, TickStyle = TickStyle.BottomRight, Width = 230, Height = 45, BackColor = Card };
    private readonly NumericUpDown darkThreshold = new() { Minimum = 20, Maximum = 140, Value = 75, Width = 82, Font = BodyFont, BackColor = MainPanelSurface, ForeColor = TextMain, BorderStyle = BorderStyle.FixedSingle, TextAlign = HorizontalAlignment.Center };
    private readonly Button colorModeButton = new() { Width = 240, Height = 30, FlatStyle = FlatStyle.Flat, Font = BodyFont, BackColor = Card, ForeColor = TextMain, Text = "자동 균형", TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(8, 0, 28, 0), Cursor = Cursors.Hand, UseVisualStyleBackColor = false };
    private readonly ContextMenuStrip colorModeMenu = new() { BackColor = Card, ForeColor = TextMain, Font = BodyFont, ShowImageMargin = false };
    private int colorModeIndex;
    private readonly CheckBox referencePoint = new() { Text = "중앙 기준점 표시", Checked = true, AutoSize = true, ForeColor = TextMain, BackColor = Color.Transparent, Font = BodyFont };
    private readonly Button colorFilterButton;
    private readonly TrackBar mouseSpeedSlider = new() { Minimum = 50, Maximum = 20000, Value = 5000, TickFrequency = 19950, TickStyle = TickStyle.BottomRight, Width = 230, Height = 45, BackColor = Card };
    private readonly TrackBar mouseSensitivitySlider = new() { Minimum = 10, Maximum = 300, Value = 100, TickFrequency = 290, TickStyle = TickStyle.BottomRight, Width = 230, Height = 45, BackColor = Card };
    private readonly Label mouseSpeedValue = new() { AutoSize = true, ForeColor = Accent, Font = BodyFont };
    private readonly TrackBar mouseSmoothing = new() { Minimum = 0, Maximum = 100, Value = 0, TickFrequency = 100, TickStyle = TickStyle.BottomRight, Width = 230, Height = 45, BackColor = Card };
    private readonly Button mouseToggleButton;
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
    private int accordionAnimationStartHeight;
    private DateTime accordionAnimationStartedAt;
    private int drawerPreferredHeight = 650;

    private const int ControlBarHeight = 160;
    private const int AccordionHeaderHeight = 36;
    private const int AccordionAnimationDurationMs = 420;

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
        ClientSize = new Size(550, ControlBarHeight);
        MinimumSize = new Size(530, ControlBarHeight);
        MaximumSize = new Size(720, 1100);
        SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer, true);

        string[] colorModes = ["자동 균형", "어두운 장면 밝힘", "블루라이트 감소", "따뜻한 색상 고정"];
        colorModeMenu.MinimumSize = new Size(colorModeButton.Width, 0);
        colorModeMenu.Renderer = new ColorModeMenuRenderer();
        colorModeMenu.Opening += (_, _) =>
        {
            colorModeMenu.Items.Clear();
            for (int i = 0; i < colorModes.Length; i++)
            {
                if (i == colorModeIndex) continue;
                int selectedIndex = i;
                var item = new ToolStripMenuItem(colorModes[i]) { BackColor = Card, ForeColor = TextMain, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(8, 0, 20, 0), AutoSize = false, Size = new Size(colorModeButton.Width, 34) };
                item.Click += (_, _) =>
                {
                    colorModeIndex = selectedIndex;
                    colorModeButton.Text = colorModes[selectedIndex];
                    ApplyColorSettings();
                };
                colorModeMenu.Items.Add(item);
            }
        };
        colorModeButton.FlatAppearance.BorderSize = 1;
        colorModeButton.FlatAppearance.BorderColor = Color.FromArgb(66, 91, 119);
        colorModeButton.FlatAppearance.MouseOverBackColor = Color.FromArgb(39, 59, 82);
        colorModeButton.Paint += (_, e) =>
        {
            int x = colorModeButton.ClientSize.Width - 16;
            int y = colorModeButton.ClientSize.Height / 2;
            using var pen = new Pen(Accent, 1.8F) { StartCap = System.Drawing.Drawing2D.LineCap.Round, EndCap = System.Drawing.Drawing2D.LineCap.Round };
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            e.Graphics.DrawLines(pen, new Point[] { new(x - 4, y - 2), new(x, y + 2), new(x + 4, y - 2) });
        };
        colorFilterButton = AccentButton("보정 켜기");
        mouseToggleButton = AccentButton("마우스 보정 시작");
        mouseToggleButton.AutoSize = false;
        mouseToggleButton.Size = new Size(164, 36);
        recordStart = AccentButton("● 녹화 시작");
        recordPause = QuietButton("일시정지");
        recordStop = QuietButton("■ 녹화 정지");

        shell.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
        shell.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        shell.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        shell.BackColor = MainPanelSurface;
        Controls.Add(shell);

        shell.Controls.Add(BuildTitleBar(out minimizeButton, out expandButton, out closeButton), 0, 0);
        shell.Controls.Add(BuildTargetPicker(), 0, 1);
        shell.Controls.Add(BuildTabs(), 0, 2);
        drawerPopup.Controls.Add(drawer);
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
        colorModeButton.Click += (_, _) => colorModeMenu.Show(colorModeButton, new Point(0, colorModeButton.Height));
        brightnessStrength.ValueChanged += (_, _) => ApplyColorSettings();
        darkThreshold.ValueChanged += (_, _) => ApplyColorSettings();
        referencePoint.CheckedChanged += (_, _) => ApplyColorSettings();
        colorFilterButton.Click += (_, _) =>
        {
            calm.SetFilterEnabled(!calm.IsFilterEnabled);
            UpdateFilterButton();
        };
        mouseSpeedSlider.ValueChanged += (_, _) => mouse.SetMaximumSpeed(mouseSpeedSlider.Value);
        mouseSensitivitySlider.ValueChanged += (_, _) => mouse.SetSensitivity(mouseSensitivitySlider.Value);
        mouseSmoothing.ValueChanged += (_, _) =>
        {
            mouse.SetSmoothing(mouseSmoothing.Value);
        };
        mouseToggleButton.Click += (_, _) =>
        {
            mouse.SetCorrectionActive(!mouse.IsActive);
            UpdateMouseButton();
        };
        UpdateFilterButton();
        UpdateMouseButton();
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
            mouse.SetMaximumSpeed(mouseSpeedSlider.Value);
            mouse.SetSensitivity(mouseSensitivitySlider.Value);
            mouse.SetSmoothing(mouseSmoothing.Value);
        };
        Activated += (_, _) =>
        {
            if (WindowState != FormWindowState.Minimized) TopMost = true;
        };
        LocationChanged += (_, _) =>
        {
            if (drawerPopup.Visible) PositionDrawerPopup();
        };
        Resize += (_, _) =>
        {
            if (WindowState == FormWindowState.Minimized)
                drawerPopup.Hide();
            else if (drawerOpen && !drawerPopup.Visible)
            {
                PositionDrawerPopup();
                drawerPopup.Show(this);
            }
        };
        FormClosing += (_, e) =>
        {
            if (!recorder.ConfirmShutdown()) { e.Cancel = true; return; }
            stateTimer.Stop();
            drawerAnimationTimer.Stop();
            drawerPopup.Close();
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
        var card = new GlassPanel { Dock = DockStyle.Fill, Padding = new Padding(11, 5, 9, 5), Margin = new Padding(7, 2, 7, 2), BackColor = Card };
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
        refreshButton.FlatAppearance.BorderSize = 0;
        refreshButton.BackColor = Color.FromArgb(35, 54, 79);
        refreshButton.ForeColor = TextMain;
        correctionToggle.FlatAppearance.BorderSize = 0;
        correctionToggle.BackColor = Color.FromArgb(29, 76, 69);
        correctionToggle.ForeColor = Color.White;
        correctionToggle.Font = new Font(UiFont, 10.5F, FontStyle.Bold);
        correctionToggle.FlatAppearance.MouseOverBackColor = Color.FromArgb(38, 105, 91);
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
            var button = new Button { Text = labels[i], Dock = DockStyle.Fill, FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(31, 49, 74), ForeColor = TextMain, Font = new Font(UiFont, 10F, FontStyle.Bold), Margin = new Padding(2, 1, 2, 1), Enabled = true, Cursor = Cursors.Hand };
            button.UseVisualStyleBackColor = false;
            button.FlatAppearance.BorderSize = 0;
            button.FlatAppearance.MouseOverBackColor = Color.FromArgb(42, 67, 98);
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
        var brightnessCard = NewCard(430, 230);
        brightnessCard.Controls.Add(CardTitle("밝기 · 색상"));
        AddRow(brightnessCard, "밝기 보정 강도", brightnessStrength, 42);
        AddRow(brightnessCard, "색상 모드", colorModeButton, 98);
        brightnessCard.Controls.Add(new Label { Text = "밝기 판정 기준", AutoSize = true, ForeColor = TextMain, Font = BodyFont, Location = new Point(16, 145), BackColor = Color.Transparent });
        darkThreshold.Location = new Point(153, 140);
        brightnessCard.Controls.Add(darkThreshold);
        referencePoint.Location = new Point(250, 142);
        brightnessCard.Controls.Add(referencePoint);
        brightnessCard.Controls.Add(colorFilterButton);
        colorFilterButton.Location = new Point(16, 178);

        var mouseCard = NewCard(430, 257);
        mouseCard.Controls.Add(CardTitle("마우스 절대 속도 제한"));
        mouseSpeedSlider.Dock = DockStyle.None;
        mouseSpeedSlider.Anchor = AnchorStyles.Left | AnchorStyles.Top;
        mouseSpeedSlider.Margin = Padding.Empty;
        AddRow(mouseCard, "절대 속도 상한", mouseSpeedSlider, 42);
        mouseSensitivitySlider.Dock = DockStyle.None;
        mouseSensitivitySlider.Anchor = AnchorStyles.Left | AnchorStyles.Top;
        mouseSensitivitySlider.Margin = Padding.Empty;
        AddRow(mouseCard, "절대 감도", mouseSensitivitySlider, 98);
        mouseSmoothing.Dock = DockStyle.None;
        mouseSmoothing.Anchor = AnchorStyles.Left | AnchorStyles.Top;
        mouseSmoothing.Width = brightnessStrength.Width;
        mouseSmoothing.Height = brightnessStrength.Height;
        mouseSmoothing.Margin = Padding.Empty;
        AddRow(mouseCard, "부드러움", mouseSmoothing, 154);
        mouseSpeedValue.Text = string.Empty;
        mouseSpeedValue.ForeColor = Color.OrangeRed;
        mouseSpeedValue.Location = new Point(174, 220);
        mouseCard.Controls.Add(mouseSpeedValue);
        mouseToggleButton.Location = new Point(16, 209);
        mouseCard.Controls.Add(mouseToggleButton);

        var fovCard = NewCard(430, 108);
        fovCard.Controls.Add(fovModuleHost);

        correctionContent.Padding = new Padding(8, 1, 8, 4);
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
            Margin = new Padding(0, 1, 0, 1)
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
            BackColor = Color.FromArgb(32, 50, 75),
            ForeColor = TextMain,
            Font = CardTitleFont,
            UseVisualStyleBackColor = false,
            Cursor = Cursors.Hand,
            Margin = Padding.Empty
        };
        header.FlatAppearance.BorderSize = 0;
        header.FlatAppearance.MouseOverBackColor = Color.FromArgb(42, 67, 98);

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
        accordionAnimationStartHeight = 0;
        accordionAnimationStartedAt = DateTime.UtcNow;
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
            if (!ReferenceEquals(accordionAnimationTarget, section))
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
        accordionAnimationStartHeight = section.Root.Height;
        accordionAnimationStartedAt = DateTime.UtcNow;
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
            double progress = Math.Clamp((DateTime.UtcNow - accordionAnimationStartedAt).TotalMilliseconds / AccordionAnimationDurationMs, 0d, 1d);
            double eased = progress * progress * (3d - 2d * progress);
            section.Root.Height = (int)Math.Round(section.ExpandedHeight * eased);
            if (progress >= 1d)
            {
                section.Root.Height = section.ExpandedHeight;
                revealSectionIndex++;
                if (revealSectionIndex < integratedSections.Count)
                    accordionAnimationStartedAt = DateTime.UtcNow;
            }
            return;
        }

        if (accordionAnimationTarget is not { } target)
        {
            drawerAnimationTimer.Stop();
            return;
        }

        double animationProgress = Math.Clamp((DateTime.UtcNow - accordionAnimationStartedAt).TotalMilliseconds / AccordionAnimationDurationMs, 0d, 1d);
        double easedProgress = animationProgress * animationProgress * (3d - 2d * animationProgress);
        target.Root.Height = (int)Math.Round(accordionAnimationStartHeight + (accordionAnimationTargetHeight - accordionAnimationStartHeight) * easedProgress);
        if (animationProgress < 1d) return;

        target.Root.Height = accordionAnimationTargetHeight;
        target.Body.Visible = target.IsExpanded;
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
            ? Color.FromArgb(35, 64, 91)
            : Color.FromArgb(27, 43, 65);
    }

    private void BuildRecordingPage()
    {
        var content = new FlowLayoutPanel { Dock = DockStyle.Top, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, BackColor = Color.Transparent };
        content.Controls.Add(SectionTitle("현재 창 녹화"));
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
        content.Controls.Add(SectionTitle("데이터"));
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
            ? Color.FromArgb(47, 55, 69)
            : anyEnabled ? Color.FromArgb(29, 76, 69) : Color.FromArgb(31, 49, 74);
        correctionToggle.ForeColor = Color.White;
    }

    private void SetFeatureTabsEnabled(bool enabled)
    {
        foreach (Button tab in tabs.Take(3))
        {
            // Keep the native button enabled so Windows does not replace its bright text with disabled gray.
            // OpenTab still ignores feature tabs until a target window has been selected.
            tab.Enabled = true;
            tab.UseVisualStyleBackColor = false;
            tab.BackColor = enabled ? Color.FromArgb(31, 49, 74) : Color.FromArgb(27, 42, 63);
            tab.ForeColor = enabled ? TextMain : Color.FromArgb(174, 193, 217);
            tab.Cursor = enabled ? Cursors.Hand : Cursors.Default;
        }
    }

    private void ApplyColorSettings() => calm.SetIntegratedOptions(brightnessStrength.Value, (int)darkThreshold.Value, colorModeIndex, referencePoint.Checked);

    private void UpdateFilterButton()
    {
        bool active = calm.IsFilterEnabled;
        colorFilterButton.Text = active ? "보정 끄기" : "보정 켜기";
        colorFilterButton.BackColor = active ? Color.FromArgb(26, 82, 70) : Color.FromArgb(16, 27, 45);
        colorFilterButton.FlatAppearance.MouseOverBackColor = active ? Color.FromArgb(40, 116, 96) : Color.FromArgb(35, 48, 67);
    }

    private void UpdateMouseButton()
    {
        bool active = mouse.IsActive;
        mouseToggleButton.Text = active ? "마우스 보정 중지" : "마우스 보정 시작";
        mouseToggleButton.BackColor = active ? Color.FromArgb(26, 82, 70) : Color.FromArgb(16, 27, 45);
        mouseToggleButton.FlatAppearance.MouseOverBackColor = active ? Color.FromArgb(40, 116, 96) : Color.FromArgb(35, 48, 67);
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
            tabs[i].BackColor = i == index ? Color.FromArgb(27, 83, 73) : Color.FromArgb(31, 49, 74);
            tabs[i].ForeColor = i == index ? Color.White : TextMain;
        }
        ResizeDocked(new Size(550, GetDrawerHeight()));
        if (!drawerPopup.Visible) drawerPopup.Show(this);
        drawerPopup.BringToFront();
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
        drawerPopup.Hide();
        drawerPopup.ClientSize = new Size(1, 1);
        Opacity = 1.0;
        ResizeDocked(new Size(550, GetDrawerHeight()));
    }

    private void ToggleExpanded()
    {
        large = !large;
        if (!drawerOpen)
        {
            OpenTab(targetPicker.SelectedItem is WindowChoice ? Math.Max(selectedTab, 0) : 3);
            return;
        }
        ResizeDocked(new Size(550, GetDrawerHeight()));
    }

    private int GetDrawerHeight()
    {
        if (large) return ExpandedHeight();
        return selectedTab == 0 ? 740 : 590;
    }

    private static int ExpandedHeight() => Math.Max(500, Screen.PrimaryScreen?.WorkingArea.Height - 30 ?? 760);

    private void ResizeDocked(Size size)
    {
        drawerPreferredHeight = size.Height;
        PositionDrawerPopup();
    }

    private void PositionDrawerPopup()
    {
        var area = Screen.FromControl(this).WorkingArea;
        int maxWidth = Math.Max(1, area.Width - 16);
        int popupWidth = Math.Min(550, maxWidth);
        int spaceAbove = Math.Max(0, Top - area.Top - 8);
        int spaceBelow = Math.Max(0, area.Bottom - Bottom - 8);
        bool openAbove = spaceBelow < drawerPreferredHeight && spaceAbove > spaceBelow;
        int availableHeight = openAbove ? spaceAbove : spaceBelow;
        int popupHeight = Math.Min(drawerPreferredHeight, availableHeight);
        if (popupHeight <= 0) return;

        drawerPopup.ClientSize = new Size(popupWidth, popupHeight);
        int minX = area.Left + 8;
        int maxX = Math.Max(minX, area.Right - popupWidth - 8);
        int x = Math.Clamp(Left, minX, maxX);
        int y = openAbove ? Top - popupHeight : Bottom;
        y = Math.Clamp(y, area.Top + 8, area.Bottom - popupHeight - 8);
        drawerPopup.Location = new Point(x, y);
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
        var button = new Button { Text = text, AccessibleName = accessibleName, Dock = DockStyle.Fill, FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(26, 40, 61), ForeColor = TextMain, Font = new Font(UiFont, 13F), Margin = new Padding(1, 6, 1, 6), Cursor = Cursors.Hand };
        button.FlatAppearance.BorderSize = 0;
        button.FlatAppearance.MouseOverBackColor = Color.FromArgb(42, 67, 98);
        return button;
    }

    private static Button AccentButton(string text)
    {
        var button = new Button { Text = text, AutoSize = true, Height = 36, FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(26, 82, 70), ForeColor = Color.White, Font = new Font(UiFont, 10.2F, FontStyle.Bold), Cursor = Cursors.Hand, Padding = new Padding(12, 0, 12, 0) };
        button.FlatAppearance.BorderSize = 0;
        button.FlatAppearance.MouseOverBackColor = Color.FromArgb(40, 116, 96);
        return button;
    }

    private static Button QuietButton(string text)
    {
        var button = new Button { Text = text, AutoSize = true, Height = 36, FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(31, 49, 74), ForeColor = TextMain, Font = new Font(UiFont, 10F), Cursor = Cursors.Hand, Padding = new Padding(10, 0, 10, 0) };
        button.FlatAppearance.BorderSize = 0;
        button.FlatAppearance.MouseOverBackColor = Color.FromArgb(42, 67, 98);
        return button;
    }

    private static GlassPanel NewCard(int width, int height) => new() { Width = width, Height = height, BackColor = Card, Padding = new Padding(12), Margin = new Padding(2, 5, 2, 8), Font = BodyFont };

    private static Label CardTitle(string text) => new() { Text = text, AutoSize = true, ForeColor = Accent, Font = CardTitleFont, Location = new Point(14, 12), BackColor = Color.Transparent };

    private static Control SectionTitle(string title)
    {
        var panel = new Panel { Width = 430, Height = 32, BackColor = Color.Transparent, Margin = new Padding(3, 3, 3, 1) };
        panel.Controls.Add(new Label { Text = title, AutoSize = true, ForeColor = TextMain, Font = new Font(UiFont, 11.5F, FontStyle.Bold), Location = new Point(2, 0), BackColor = Color.Transparent });
        return panel;
    }

    private static void AddRow(Control card, string label, Control control, int top)
    {
        card.Controls.Add(new Label { Text = label, AutoSize = true, ForeColor = TextMain, Font = BodyFont, Location = new Point(16, top + 5), BackColor = Color.Transparent });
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

    private sealed class ColorModeMenuRenderer : ToolStripProfessionalRenderer
    {
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            Rectangle textBounds = e.Item.ContentRectangle;
            textBounds.X = e.TextRectangle.X;
            textBounds.Width = e.TextRectangle.Width;
            TextRenderer.DrawText(
                e.Graphics,
                e.Text,
                e.TextFont,
                textBounds,
                e.TextColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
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

}
