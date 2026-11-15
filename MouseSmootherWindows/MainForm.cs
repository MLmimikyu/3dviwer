using System.Text;

namespace MouseSmootherWindows;

public sealed class MainForm : UserControl
{
    private const int EmergencyHotkeyId = 1;
    private readonly NumericUpDown speed = new() { Minimum = 50, Maximum = 20000, Value = 5000, Increment = 250, Width = 110 };
    private readonly TrackBar speedSlider = new() { Minimum = 50, Maximum = 20000, Value = 5000, TickFrequency = 1000, Width = 330 };
    private readonly TrackBar smoothingSlider = new() { Minimum = 0, Maximum = 100, Value = 0, TickFrequency = 10, Width = 330 };
    private readonly Label smoothingValue = new() { Text = "0%", AutoSize = true, Margin = new Padding(4, 7, 0, 0) };
    private readonly ComboBox targetWindows = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 300 };
    private readonly Button refreshWindowsButton = new() { Text = "창 새로고침", AutoSize = true };
    private readonly FlowLayoutPanel windowRow = new() { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false };
    private readonly Button startButton = new() { Text = "속도 제한 시작", AutoSize = true };
    private readonly Button stopButton = new() { Text = "중지 / 원본 입력 복구 (Ctrl+Alt+F8)", AutoSize = true, Enabled = false };
    private readonly Button rightTestButton = new() { Text = "오른쪽 500 counts/s · 1초 테스트", AutoSize = true, Enabled = false };
    private readonly Label status = new() { Text = "게임 창을 선택한 뒤 시작하세요.", AutoSize = true };
    private readonly MouseSmootherEngine engine;
    private readonly System.Windows.Forms.Timer foregroundTimer = new() { Interval = 250 };
    private TableLayoutPanel? interfaceLayout;
    private bool integratedMode;
    private WindowChoice? selectedTarget;
    public bool IntegratedMode
    {
        get => integratedMode;
        set
        {
            integratedMode = value;
            if (value) RemoveStandaloneWindowPicker();
        }
    }
    public bool IsActive => engine.IsActive;
    public bool OutputFailed => engine.OutputFailed;
    public int MaximumSpeed => (int)speed.Value;

    public MainForm()
    {
        BackColor = Color.White;
        Font = new Font("Segoe UI", 10F);

        engine = new MouseSmootherEngine();
        speed.ValueChanged += (_, _) =>
        {
            engine.MaxSpeed = (double)speed.Value;
            speedSlider.Value = Math.Clamp((int)speed.Value, speedSlider.Minimum, speedSlider.Maximum);
        };
        speedSlider.ValueChanged += (_, _) => speed.Value = Math.Clamp(speedSlider.Value, (int)speed.Minimum, (int)speed.Maximum);
        smoothingSlider.ValueChanged += (_, _) =>
        {
            engine.Smoothing = smoothingSlider.Value;
            smoothingValue.Text = $"{smoothingSlider.Value}%";
        };
        startButton.Click += (_, _) => StartSmoothing();
        stopButton.Click += (_, _) => StopSmoothing();
        rightTestButton.Click += (_, _) => StartRightwardDiagnostic();
        refreshWindowsButton.Click += (_, _) => RefreshWindows();
        targetWindows.SelectedIndexChanged += (_, _) => UpdateTargetWindow();
        foregroundTimer.Tick += (_, _) => UpdateForegroundStatus();
        BuildInterface();
        if (!IntegratedMode) RefreshWindows();
        foregroundTimer.Start();
    }

    private void BuildInterface()
    {
        var heading = new Label { Text = "Mouse Smoother", Font = new Font(Font.FontFamily, 19, FontStyle.Bold), AutoSize = true };
        var description = new Label
        {
            Text = "최대 속도는 절대 상한입니다. 부드러움을 높이면 상한까지 부드럽게 가속합니다.",
            ForeColor = Color.DimGray, AutoSize = true
        };
        var speedRow = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
        speedRow.Controls.Add(new Label { Text = "절대 속도 상한", AutoSize = true, Margin = new Padding(0, 7, 10, 0) });
        speedRow.Controls.Add(speed);
        speedRow.Controls.Add(new Label { Text = "counts/s", AutoSize = true, Margin = new Padding(4, 7, 0, 0) });
        var smoothingRow = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
        smoothingRow.Controls.Add(new Label { Text = "부드러움", AutoSize = true, Margin = new Padding(0, 7, 10, 0) });
        smoothingRow.Controls.Add(smoothingSlider);
        smoothingRow.Controls.Add(smoothingValue);
        windowRow.Controls.Add(new Label { Text = "적용할 게임 창", AutoSize = true, Margin = new Padding(0, 7, 10, 0) });
        windowRow.Controls.Add(targetWindows);
        windowRow.Controls.Add(refreshWindowsButton);
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
        buttons.Controls.Add(startButton);
        buttons.Controls.Add(stopButton);
        buttons.Controls.Add(rightTestButton);
        var warning = new Label
        {
            Text = "선택된 게임 창에만 적용합니다. 입력을 반대로 상쇄한 뒤 최대 속도 내에서 재생합니다.\nCtrl+Alt+F8은 언제든 보정을 중지합니다. 경쟁 게임이나 안티치트가 있는 게임에서는 사용하지 마세요.",
            ForeColor = Color.Firebrick, AutoSize = true
        };

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(22), RowCount = 9, ColumnCount = 1 };
        interfaceLayout = layout;
        for (int i = 0; i < 8; i++) layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.Controls.Add(heading);
        layout.Controls.Add(description);
        layout.Controls.Add(windowRow);
        layout.Controls.Add(speedRow);
        layout.Controls.Add(speedSlider);
        layout.Controls.Add(smoothingRow);
        layout.Controls.Add(buttons);
        layout.Controls.Add(status);
        layout.Controls.Add(warning);
        Controls.Add(layout);
    }

    private void RemoveStandaloneWindowPicker()
    {
        if (interfaceLayout is null || !interfaceLayout.Controls.Contains(windowRow)) return;
        interfaceLayout.Controls.Remove(windowRow);
        interfaceLayout.RowCount = 8;
        interfaceLayout.RowStyles.Clear();
        for (int i = 0; i < 7; i++) interfaceLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        interfaceLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        targetWindows.Items.Clear();
        selectedTarget = null;
        engine.TargetWindow = IntPtr.Zero;
        startButton.Enabled = false;
    }

    private void StartSmoothing()
    {
        if (selectedTarget is not WindowChoice selected || !NativeMethods.IsWindow(selected.Handle))
        {
            status.Text = "적용할 게임 창을 선택하고 창 목록을 새로고침하세요.";
            return;
        }

        engine.MaxSpeed = (double)speed.Value;
        engine.TargetWindow = selected.Handle;
        engine.Start();
        status.Text = "보정 시작 - 선택한 게임 창이 활성화되면 적용됩니다.";
        status.ForeColor = Color.DarkOrange;
        startButton.Enabled = false;
        stopButton.Enabled = true;
        rightTestButton.Enabled = true;
        targetWindows.Enabled = false;
        refreshWindowsButton.Enabled = false;
        UpdateForegroundStatus();
    }

    private void StopSmoothing()
    {
        engine.Stop();
        status.Text = "중지됨 - 원본 마우스 입력 전달";
        status.ForeColor = SystemColors.ControlText;
        startButton.Enabled = true;
        stopButton.Enabled = false;
        rightTestButton.Enabled = false;
        targetWindows.Enabled = true;
        refreshWindowsButton.Enabled = true;
        if (IntegratedMode) UpdateIdleStatus();
        else UpdateTargetWindow();
    }

    private void RefreshWindows()
    {
        IntPtr previous = (targetWindows.SelectedItem as WindowChoice)?.Handle ?? IntPtr.Zero;
        targetWindows.BeginUpdate();
        try
        {
            targetWindows.Items.Clear();
            NativeMethods.EnumWindows((window, _) =>
            {
                if (!NativeMethods.IsWindowVisible(window)) return true;
                NativeMethods.GetWindowThreadProcessId(window, out uint processId);
                if (processId == (uint)Environment.ProcessId) return true;

                int length = NativeMethods.GetWindowTextLength(window);
                if (length <= 0) return true;
                var title = new StringBuilder(length + 1);
                NativeMethods.GetWindowText(window, title, title.Capacity);
                string text = title.ToString().Trim();
                if (text.Length > 0) targetWindows.Items.Add(new WindowChoice(window, text));
                return true;
            }, IntPtr.Zero);

            int selectedIndex = -1;
            for (int i = 0; i < targetWindows.Items.Count; i++)
            {
                if (targetWindows.Items[i] is WindowChoice choice && choice.Handle == previous)
                {
                    selectedIndex = i;
                    break;
                }
            }
            targetWindows.SelectedIndex = selectedIndex >= 0
                ? selectedIndex
                : (targetWindows.Items.Count > 0 ? 0 : -1);
        }
        finally
        {
            targetWindows.EndUpdate();
        }

        UpdateTargetWindow();
    }

    private void UpdateTargetWindow()
    {
        selectedTarget = targetWindows.SelectedItem as WindowChoice;
        engine.TargetWindow = selectedTarget?.Handle ?? IntPtr.Zero;
        UpdateIdleStatus();
    }

    private void UpdateIdleStatus()
    {
        if (!engine.IsActive)
        {
            startButton.Enabled = selectedTarget is not null;
            status.Text = selectedTarget is null
                ? "게임 창을 선택한 뒤 시작하세요."
                : $"선택됨 - {selectedTarget.Title} (이 창이 활성일 때만 보정)";
            status.ForeColor = SystemColors.ControlText;
        }
    }

    public void UseSharedWindow(IntPtr handle, string title)
    {
        selectedTarget = handle == IntPtr.Zero ? null : new WindowChoice(handle, title);
        engine.TargetWindow = handle;
        UpdateIdleStatus();
    }

    public void StartRightwardDiagnostic()
    {
        try
        {
            engine.StartRightwardDiagnostic();
            status.Text = "오른쪽 테스트 대기 중 - 선택한 게임 창으로 전환하세요.";
            status.ForeColor = Color.DarkOrange;
        }
        catch (InvalidOperationException exception)
        {
            status.Text = exception.Message;
            status.ForeColor = Color.Firebrick;
        }
    }

    private void UpdateForegroundStatus()
    {
        if (!engine.IsActive) return;
        if (engine.OutputFailed)
        {
            status.Text = "보정 입력 전송에 실패했습니다. 게임과 제어 센터를 같은 권한으로 실행하세요.";
            status.ForeColor = Color.Firebrick;
            return;
        }
        var selected = selectedTarget;
        if (selected is null || !NativeMethods.IsWindow(selected.Handle))
        {
            status.Text = "선택한 창이 닫혔습니다. 중지 후 창을 다시 선택하세요.";
            status.ForeColor = Color.Firebrick;
            return;
        }

        bool isTargetForeground = NativeMethods.GetForegroundWindow() == selected.Handle;
        status.Text = isTargetForeground
            ? $"보정 중 - {selected.Title} · 최대 {speed.Value:0} counts/s"
            : $"대기 중 - {selected.Title} 창 안에서만 보정합니다.";
        status.ForeColor = isTargetForeground ? Color.DarkGreen : Color.DarkOrange;
    }

    private sealed record WindowChoice(IntPtr Handle, string Title)
    {
        public override string ToString() => Title;
    }

    public void SetMaximumSpeed(int value)
    {
        speed.Value = Math.Clamp(value, (int)speed.Minimum, (int)speed.Maximum);
        engine.MaxSpeed = (double)speed.Value;
    }

    public void SetSmoothing(int value)
    {
        smoothingSlider.Value = Math.Clamp(value, smoothingSlider.Minimum, smoothingSlider.Maximum);
        engine.Smoothing = smoothingSlider.Value;
        smoothingValue.Text = $"{smoothingSlider.Value}%";
    }

    public void SetSensitivity(int value) => engine.Sensitivity = Math.Clamp(value, 10, 300);

    public void SetCorrectionActive(bool active)
    {
        if (active && !engine.IsActive) StartSmoothing();
        else if (!active && engine.IsActive) StopSmoothing();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if (!IntegratedMode && !NativeMethods.RegisterHotKey(Handle, EmergencyHotkeyId, NativeMethods.ModNoRepeat | 0x0001 | 0x0002, (uint)Keys.F8))
            BeginInvoke(() => status.Text = "Ctrl+Alt+F8 단축키를 등록하지 못했습니다. 중지 버튼을 사용하세요.");
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        if (!IntegratedMode) NativeMethods.UnregisterHotKey(Handle, EmergencyHotkeyId);
        base.OnHandleDestroyed(e);
    }

    protected override void WndProc(ref Message message)
    {
        if (message.Msg == NativeMethods.WmHotkey && message.WParam.ToInt32() == EmergencyHotkeyId) StopSmoothing();
        base.WndProc(ref message);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            foregroundTimer.Dispose();
            engine.Dispose();
        }
        base.Dispose(disposing);
    }
}
