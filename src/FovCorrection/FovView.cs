using ControlCenter.Modules;

namespace FovCorrection;

/// <summary>Settings card shown inside the Control Center's FOV section.</summary>
internal sealed class FovView : UserControl
{
    // Same palette and font as the Control Center so the module blends in.
    private const string UiFont = "Gulim";
    private static readonly Color Card = Color.FromArgb(27, 41, 63);
    private static readonly Color Surface = Color.FromArgb(16, 27, 45);
    private static readonly Color TextMain = Color.FromArgb(223, 235, 249);
    private static readonly Color TextMuted = Color.FromArgb(159, 179, 204);
    private static readonly Color Accent = Color.FromArgb(79, 231, 194);
    private static readonly Font BodyFont = new(UiFont, 10.5F);
    private static readonly Font SmallFont = new(UiFont, 9.5F);
    private static readonly Font TitleFont = new(UiFont, 11.5F, FontStyle.Bold);

    private readonly FovEngine engine;
    private readonly FovSettings settings;
    private readonly IntPtr? target;
    private readonly System.Windows.Forms.Timer refreshTimer = new() { Interval = 100 };

    private readonly TrackBar maxRestriction = NewSlider(0, 60);
    private readonly TrackBar fullEffectSpeed = NewSlider(300, 6000);
    private readonly TrackBar baseRestriction = NewSlider(0, 30);
    private readonly Label maxValue = ValueLabel();
    private readonly Label speedValue = ValueLabel();
    private readonly Label baseValue = ValueLabel();
    private readonly CheckBox movementKeys = new() { Text = "이동 키(WASD·방향키) 반영", AutoSize = true, ForeColor = TextMain, BackColor = Color.Transparent, Font = BodyFont };
    private readonly Label liveStatus = new() { AutoSize = true, ForeColor = TextMuted, Font = SmallFont, BackColor = Color.Transparent };
    private readonly Button toggleButton = new() { Width = 150, Height = 32, FlatStyle = FlatStyle.Flat, ForeColor = Color.White, Font = new Font(UiFont, 10F, FontStyle.Bold), Cursor = Cursors.Hand, UseVisualStyleBackColor = false };
    private readonly NumericUpDown monitorInches = new() { Minimum = 10, Maximum = 100, DecimalPlaces = 1, Increment = 0.5m, Width = 70 };
    private readonly NumericUpDown distanceCm = new() { Minimum = 20, Maximum = 400, Width = 70 };
    private readonly Label fovResult = new() { AutoSize = true, MaximumSize = new Size(390, 0), ForeColor = TextMain, Font = SmallFont, BackColor = Color.Transparent };

    public FovView(FovEngine engine, FovSettings settings, IntPtr? target)
    {
        this.engine = engine;
        this.settings = settings;
        this.target = target;
        BackColor = Card;
        AutoScroll = true;
        Font = BodyFont;

        maxRestriction.Value = Math.Clamp(settings.MaxRestrictionPercent, maxRestriction.Minimum, maxRestriction.Maximum);
        fullEffectSpeed.Value = Math.Clamp(settings.FullEffectSpeed, fullEffectSpeed.Minimum, fullEffectSpeed.Maximum);
        baseRestriction.Value = Math.Clamp(settings.BaseRestrictionPercent, baseRestriction.Minimum, baseRestriction.Maximum);
        movementKeys.Checked = settings.ReactToMovementKeys;
        monitorInches.Value = Math.Clamp(settings.MonitorInches, monitorInches.Minimum, monitorInches.Maximum);
        distanceCm.Value = Math.Clamp(settings.ViewingDistanceCm, distanceCm.Minimum, distanceCm.Maximum);
        foreach (var box in new[] { monitorInches, distanceCm })
        {
            box.Font = BodyFont;
            box.BackColor = Surface;
            box.ForeColor = TextMain;
            box.BorderStyle = BorderStyle.FixedSingle;
            box.TextAlign = HorizontalAlignment.Center;
        }
        toggleButton.FlatAppearance.BorderSize = 0;

        Controls.Add(new Label { Text = "동적 시야 제한", AutoSize = true, ForeColor = Accent, Font = TitleFont, Location = new Point(2, 0), BackColor = Color.Transparent });
        var resetButton = new Button
        {
            Text = "기본값으로", Size = new Size(96, 26), Location = new Point(296, 0), FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(31, 49, 74), ForeColor = TextMain, Font = SmallFont, Cursor = Cursors.Hand, UseVisualStyleBackColor = false
        };
        resetButton.FlatAppearance.BorderSize = 0;
        resetButton.FlatAppearance.MouseOverBackColor = Color.FromArgb(42, 67, 98);
        resetButton.Click += (_, _) => ResetCorrectionDefaults();
        Controls.Add(resetButton);
        AddSliderRow("최대 시야 축소", maxRestriction, maxValue, 30);
        AddSliderRow("최대 효과 속도", fullEffectSpeed, speedValue, 78);
        AddSliderRow("기본 비네트", baseRestriction, baseValue, 126);
        movementKeys.Location = new Point(4, 174);
        Controls.Add(movementKeys);
        toggleButton.Location = new Point(4, 204);
        Controls.Add(toggleButton);
        liveStatus.Location = new Point(164, 213);
        Controls.Add(liveStatus);

        Controls.Add(new Label { Text = "권장 게임 FOV", AutoSize = true, ForeColor = Accent, Font = TitleFont, Location = new Point(2, 252), BackColor = Color.Transparent });
        Controls.Add(new Label { Text = "모니터(인치)", AutoSize = true, ForeColor = TextMain, Font = BodyFont, Location = new Point(4, 285), BackColor = Color.Transparent });
        monitorInches.Location = new Point(102, 281);
        Controls.Add(monitorInches);
        Controls.Add(new Label { Text = "거리(cm)", AutoSize = true, ForeColor = TextMain, Font = BodyFont, Location = new Point(190, 285), BackColor = Color.Transparent });
        distanceCm.Location = new Point(262, 281);
        Controls.Add(distanceCm);
        fovResult.Location = new Point(4, 316);
        Controls.Add(fovResult);

        maxRestriction.ValueChanged += (_, _) => { settings.MaxRestrictionPercent = maxRestriction.Value; SettingsChanged(); };
        fullEffectSpeed.ValueChanged += (_, _) => { settings.FullEffectSpeed = fullEffectSpeed.Value; SettingsChanged(); };
        baseRestriction.ValueChanged += (_, _) => { settings.BaseRestrictionPercent = baseRestriction.Value; SettingsChanged(); };
        movementKeys.CheckedChanged += (_, _) => { settings.ReactToMovementKeys = movementKeys.Checked; SettingsChanged(); };
        monitorInches.ValueChanged += (_, _) => { settings.MonitorInches = monitorInches.Value; SettingsChanged(); };
        distanceCm.ValueChanged += (_, _) => { settings.ViewingDistanceCm = distanceCm.Value; SettingsChanged(); };
        toggleButton.Click += (_, _) =>
        {
            engine.SetEnabled(!engine.IsEnabled);
            RefreshState();
        };
        refreshTimer.Tick += (_, _) => RefreshState();
        refreshTimer.Start();

        UpdateValueLabels();
        UpdateFovResult();
        RefreshState();
        ControlCenterLanguage.Apply(this);
        ControlCenterLanguage.Changed += OnLanguageChanged;
    }

    private void OnLanguageChanged()
    {
        ControlCenterLanguage.Apply(this);
        UpdateFovResult();
        RefreshState();
    }

    /// <summary>Restores the vignette settings. The monitor size and distance describe the user's desk, so they stay.</summary>
    private void ResetCorrectionDefaults()
    {
        var defaults = new FovSettings();
        maxRestriction.Value = Math.Clamp(defaults.MaxRestrictionPercent, maxRestriction.Minimum, maxRestriction.Maximum);
        fullEffectSpeed.Value = Math.Clamp(defaults.FullEffectSpeed, fullEffectSpeed.Minimum, fullEffectSpeed.Maximum);
        baseRestriction.Value = Math.Clamp(defaults.BaseRestrictionPercent, baseRestriction.Minimum, baseRestriction.Maximum);
        movementKeys.Checked = defaults.ReactToMovementKeys;
    }

    private void SettingsChanged()
    {
        UpdateValueLabels();
        UpdateFovResult();
        settings.Save();
    }

    private void UpdateValueLabels()
    {
        maxValue.Text = $"{maxRestriction.Value}%";
        speedValue.Text = $"{fullEffectSpeed.Value} px/s";
        baseValue.Text = $"{baseRestriction.Value}%";
    }

    private void UpdateFovResult()
    {
        double aspect = 16.0 / 9.0;
        string aspectNote = ControlCenterLanguage.Pick("16:9 기준", "for 16:9");
        if (target is IntPtr handle && NativeMethods.GetWindowRect(handle, out var rect) && rect.Bottom - rect.Top > 0)
        {
            aspect = (rect.Right - rect.Left) / (double)(rect.Bottom - rect.Top);
            aspectNote = ControlCenterLanguage.Pick($"대상 창 비율 {aspect:0.00}:1 기준", $"for the target ratio {aspect:0.00}:1");
        }
        var (h, v) = FovCalculator.PhysicalAngles((double)monitorInches.Value, aspect, (double)distanceCm.Value);
        double vMin = FovCalculator.HorizontalToVertical(FovCalculator.RecommendedHorizontalMin, aspect);
        double vMax = FovCalculator.HorizontalToVertical(FovCalculator.RecommendedHorizontalMax, aspect);
        double hMin = FovCalculator.RecommendedHorizontalMin, hMax = FovCalculator.RecommendedHorizontalMax;
        fovResult.Text = ControlCenterLanguage.Pick(
            $"화면이 실제로 차지하는 시야각: 가로 {h:0}° · 세로 {v:0}°\n" +
            $"권장 게임 FOV: 가로 {hMin:0}–{hMax:0}° (세로 FOV를 쓰는 게임은 {vMin:0}–{vMax:0}°, {aspectNote})\n" +
            "FOV가 너무 좁으면 멀미가 심해지기 쉽습니다. 일반적인 권장 범위이며 개인차가 있습니다.",
            $"Angle the screen covers: {h:0}° horizontal · {v:0}° vertical\n" +
            $"Recommended game FOV: {hMin:0}–{hMax:0}° horizontal ({vMin:0}–{vMax:0}° for games using vertical FOV, {aspectNote})\n" +
            "A narrow FOV makes motion sickness more likely. This is a general range; people differ.");
    }

    private void RefreshState()
    {
        bool on = engine.IsEnabled;
        toggleButton.Text = ControlCenterLanguage.Text(on ? "시야 제한 끄기" : "시야 제한 켜기");
        toggleButton.BackColor = on ? Color.FromArgb(26, 82, 70) : Surface;
        toggleButton.FlatAppearance.MouseOverBackColor = on ? Color.FromArgb(40, 116, 96) : Color.FromArgb(35, 48, 67);
        if (engine.LastError is string error)
        {
            liveStatus.ForeColor = Color.FromArgb(255, 145, 125);
            liveStatus.Text = ControlCenterLanguage.Text(error);
        }
        else
        {
            liveStatus.ForeColor = TextMuted;
            liveStatus.Text = on
                ? ControlCenterLanguage.Pick($"현재 축소 {engine.Restriction * 100:0}% · 마우스 {engine.MouseSpeed:0} px/s",
                    $"Now {engine.Restriction * 100:0}% · mouse {engine.MouseSpeed:0} px/s")
                : ControlCenterLanguage.Text("꺼짐");
        }
    }

    private void AddSliderRow(string label, TrackBar slider, Label value, int top)
    {
        Controls.Add(new Label { Text = label, AutoSize = true, ForeColor = TextMain, Font = BodyFont, Location = new Point(4, top + 6), BackColor = Color.Transparent });
        slider.Location = new Point(118, top);
        Controls.Add(slider);
        value.Location = new Point(320, top + 6);
        Controls.Add(value);
    }

    private static TrackBar NewSlider(int min, int max) => new()
    {
        Minimum = min,
        Maximum = max,
        TickStyle = TickStyle.None,
        Width = 196,
        Height = 30,
        AutoSize = false,
        BackColor = Card,
        SmallChange = Math.Max(1, (max - min) / 60),
        LargeChange = Math.Max(1, (max - min) / 10)
    };

    private static Label ValueLabel() => new() { AutoSize = true, ForeColor = Accent, Font = BodyFont, BackColor = Color.Transparent };

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            ControlCenterLanguage.Changed -= OnLanguageChanged;
            refreshTimer.Dispose();
        }
        base.Dispose(disposing);
    }
}
