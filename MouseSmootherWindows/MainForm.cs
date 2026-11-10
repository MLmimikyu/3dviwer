namespace MouseSmootherWindows;

public sealed class MainForm : Form
{
    private const int EmergencyHotkeyId = 1;
    private readonly NumericUpDown speed = new() { Minimum = 50, Maximum = 5000, Value = 500, Increment = 50, Width = 110 };
    private readonly TrackBar speedSlider = new() { Minimum = 50, Maximum = 3000, Value = 500, TickFrequency = 250, Width = 330 };
    private readonly Button startButton = new() { Text = "속도 제한 시작", AutoSize = true };
    private readonly Button stopButton = new() { Text = "중지 / 원본 입력 복구 (F8)", AutoSize = true, Enabled = false };
    private readonly Label status = new() { Text = "중지됨 - 원본 마우스 입력 전달", AutoSize = true };
    private readonly MouseSmootherEngine engine;

    public MainForm()
    {
        Text = "Mouse Motion Rate Limiter for Windows";
        ClientSize = new Size(520, 330);
        MinimumSize = new Size(500, 360);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 10F);

        engine = new MouseSmootherEngine();
        speed.ValueChanged += (_, _) =>
        {
            engine.MaxSpeed = (double)speed.Value;
            speedSlider.Value = Math.Clamp((int)speed.Value, speedSlider.Minimum, speedSlider.Maximum);
        };
        speedSlider.ValueChanged += (_, _) => speed.Value = Math.Clamp(speedSlider.Value, (int)speed.Minimum, (int)speed.Maximum);
        startButton.Click += (_, _) => StartSmoothing();
        stopButton.Click += (_, _) => StopSmoothing();
        FormClosing += (_, _) => engine.Stop();
        BuildInterface();
    }

    private void BuildInterface()
    {
        var heading = new Label { Text = "Mouse Smoother", Font = new Font(Font.FontFamily, 19, FontStyle.Bold), AutoSize = true };
        var description = new Label
        {
            Text = "빠른 마우스 이동을 작은 단계로 나누어 설정한 최대 속도로 출력합니다.",
            ForeColor = Color.DimGray, AutoSize = true
        };
        var speedRow = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
        speedRow.Controls.Add(new Label { Text = "최대 이동 속도", AutoSize = true, Margin = new Padding(0, 7, 10, 0) });
        speedRow.Controls.Add(speed);
        speedRow.Controls.Add(new Label { Text = "px/s", AutoSize = true, Margin = new Padding(4, 7, 0, 0) });
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
        buttons.Controls.Add(startButton);
        buttons.Controls.Add(stopButton);
        var warning = new Label
        {
            Text = "안전: F8을 누르면 언제든 즉시 원본 마우스 입력으로 돌아갑니다.\n경쟁 게임이나 안티치트가 작동하는 게임에서는 사용하지 마세요.",
            ForeColor = Color.Firebrick, AutoSize = true
        };

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(22), RowCount = 7, ColumnCount = 1 };
        for (int i = 0; i < 6; i++) layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.Controls.Add(heading);
        layout.Controls.Add(description);
        layout.Controls.Add(speedRow);
        layout.Controls.Add(speedSlider);
        layout.Controls.Add(buttons);
        layout.Controls.Add(status);
        layout.Controls.Add(warning);
        Controls.Add(layout);
    }

    private void StartSmoothing()
    {
        engine.MaxSpeed = (double)speed.Value;
        engine.Start();
        status.Text = $"작동 중 - 최대 {speed.Value:0} px/s";
        status.ForeColor = Color.DarkGreen;
        startButton.Enabled = false;
        stopButton.Enabled = true;
    }

    private void StopSmoothing()
    {
        engine.Stop();
        status.Text = "중지됨 - 원본 마우스 입력 전달";
        status.ForeColor = SystemColors.ControlText;
        startButton.Enabled = true;
        stopButton.Enabled = false;
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if (!NativeMethods.RegisterHotKey(Handle, EmergencyHotkeyId, NativeMethods.ModNoRepeat, (uint)Keys.F8))
            BeginInvoke(() => status.Text = "F8 단축키를 등록하지 못했습니다. 중지 버튼을 사용하세요.");
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        NativeMethods.UnregisterHotKey(Handle, EmergencyHotkeyId);
        base.OnHandleDestroyed(e);
    }

    protected override void WndProc(ref Message message)
    {
        if (message.Msg == NativeMethods.WmHotkey && message.WParam.ToInt32() == EmergencyHotkeyId) StopSmoothing();
        base.WndProc(ref message);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) engine.Dispose();
        base.Dispose(disposing);
    }
}
