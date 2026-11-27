namespace ControlCenter;

public sealed partial class MainForm
{
    private Control BuildTitleBar()
    {
        var bar = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent, Margin = Padding.Empty };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 6, RowCount = 1, Padding = new Padding(12, 0, 7, 0), BackColor = Color.Transparent };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 27));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 40));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 34));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 34));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 34));
        var mark = new Label { Text = "M", Dock = DockStyle.Fill, ForeColor = Color.FromArgb(13, 25, 39), BackColor = Accent, Font = new Font(UiFont, 13F, FontStyle.Bold), TextAlign = ContentAlignment.MiddleCenter, Margin = new Padding(0, 8, 0, 8) };
        var title = new Label { Text = "MOTION SICKNESS", Dock = DockStyle.Fill, ForeColor = TextMain, Font = new Font(UiFont, 10F, FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(10, 0, 0, 0), Cursor = Cursors.SizeAll };
        var minimize = ChromeButton("−", "서랍 접기");
        var expand = ChromeButton("□", "패널 크기 전환");
        var close = ChromeButton("×", "종료");
        close.FlatAppearance.MouseOverBackColor = Color.FromArgb(169, 56, 69);
        layout.Controls.Add(mark, 0, 0);
        layout.Controls.Add(title, 1, 0);
        layout.Controls.Add(languageButton, 2, 0);
        layout.Controls.Add(minimize, 3, 0);
        layout.Controls.Add(expand, 4, 0);
        layout.Controls.Add(close, 5, 0);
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
        var row = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 5, RowCount = 1, Padding = new Padding(7, 4, 7, 4), BackColor = Color.Transparent };
        string[] labels = ["통합보정", "녹화", "자동맞춤", "데이터", "기록"];
        for (int i = 0; i < labels.Length; i++)
        {
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20));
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
        pages[HistoryTabIndex] = historyPage;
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
        var resetScreen = QuietButton("기본값으로");
        resetScreen.Location = new Point(310, 178);
        resetScreen.Click += (_, _) => ApplyCorrectionSettings(CaptureCorrectionSettings() with
        {
            BrightnessStrength = CorrectionSettings.Defaults.BrightnessStrength,
            DarkThreshold = CorrectionSettings.Defaults.DarkThreshold,
            ColorModeIndex = CorrectionSettings.Defaults.ColorModeIndex,
            ShowReferencePoint = CorrectionSettings.Defaults.ShowReferencePoint
        });
        brightnessCard.Controls.Add(resetScreen);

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
        var resetMouse = QuietButton("기본값으로");
        resetMouse.Location = new Point(310, 209);
        resetMouse.Click += (_, _) => ApplyCorrectionSettings(CaptureCorrectionSettings() with
        {
            MouseMaximumSpeed = CorrectionSettings.Defaults.MouseMaximumSpeed,
            MouseSensitivity = CorrectionSettings.Defaults.MouseSensitivity,
            MouseSmoothing = CorrectionSettings.Defaults.MouseSmoothing
        });
        mouseCard.Controls.Add(resetMouse);

        var fovCard = NewCard(430, 420);
        fovCard.Controls.Add(fovModuleHost);

        correctionContent.Padding = new Padding(8, 1, 8, 4);
        correctionContent.Controls.Add(CreateAccordionSection("화면 보정", brightnessCard));
        correctionContent.Controls.Add(CreateAccordionSection("마우스 보정", mouseCard));
        correctionContent.Controls.Add(CreateAccordionSection("FOV", fovCard));
        RouteWheelToIntegratedPage(correctionContent);
        pages[0].Controls.Add(correctionContent);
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
        var content = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, BackColor = Color.Transparent };
        var analysisCard = NewCard(430, 140);
        var analyze = QuietButton("기존 영상 분석");
        analyze.Location = new Point(16, 45);
        analyze.Click += async (_, _) => await recorder.AnalyzeVideoFromDialogAsync(drawerPopup);
        var openAnalysis = QuietButton("분석 결과 JSON 열기");
        openAnalysis.Location = new Point(194, 45);
        openAnalysis.Click += async (_, _) => await recorder.OpenSavedAnalysisAsync(drawerPopup);
        var saveAnalysis = QuietButton("최근 분석 결과 JSON 저장");
        saveAnalysis.Location = new Point(16, 88);
        saveAnalysis.Click += async (_, _) => await recorder.SaveLatestAnalysisAsync(drawerPopup);
        analysisCard.Controls.AddRange([CardTitle("영상 분석"), analyze, openAnalysis, saveAnalysis]);

        var settingsCard = NewCard(430, 101);
        var saveSettings = QuietButton("현재 설정 JSON 저장");
        saveSettings.Location = new Point(16, 45);
        saveSettings.Click += (_, _) => SaveCurrentSettings();
        var loadSettings = QuietButton("설정 JSON 불러오기");
        loadSettings.Location = new Point(206, 45);
        loadSettings.Click += (_, _) => LoadCurrentSettings();
        settingsCard.Controls.AddRange([CardTitle("보정 설정"), saveSettings, loadSettings]);

        var foldersCard = NewCard(430, 101);
        var dataFolder = QuietButton("개인정보 데이터 폴더 열기");
        dataFolder.Location = new Point(16, 45);
        dataFolder.Click += OpenDataFolder;
        var videoFolder = QuietButton("테스트 영상 폴더 열기");
        videoFolder.Location = new Point(226, 45);
        videoFolder.Click += OpenVideoFolder;
        foldersCard.Controls.AddRange([CardTitle("로컬 폴더"), dataFolder, videoFolder]);

        content.Controls.AddRange([analysisCard, settingsCard, foldersCard]);
        dataPage.Controls.Add(content);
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

    private readonly HashSet<Control> wheelRoutedControls = new();

    /// <summary>
    /// Sliders and number boxes change their value on the mouse wheel, so scrolling the page over one would
    /// silently change a correction. Inside the integrated page the wheel scrolls the page instead.
    /// </summary>
    private void RouteWheelToIntegratedPage(Control root)
    {
        foreach (Control child in root.Controls) RouteWheelToIntegratedPage(child);
        if (root is not (TrackBar or NumericUpDown) || !wheelRoutedControls.Add(root)) return;
        root.MouseWheel += (_, e) =>
        {
            if (e is HandledMouseEventArgs handled) handled.Handled = true;
            int step = Math.Max(1, SystemInformation.MouseWheelScrollLines) * 16 * e.Delta / 120;
            int top = Math.Max(0, -correctionContent.AutoScrollPosition.Y - step);
            correctionContent.AutoScrollPosition = new Point(0, top);
        };
        root.Disposed += (_, _) => wheelRoutedControls.Remove(root);
    }

    private static void AddRow(Control card, string label, Control control, int top)
    {
        card.Controls.Add(new Label { Text = label, AutoSize = true, ForeColor = TextMain, Font = BodyFont, Location = new Point(16, top + 5), BackColor = Color.Transparent });
        control.Location = new Point(153, top);
        card.Controls.Add(control);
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
