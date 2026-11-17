using System.Drawing.Drawing2D;

namespace ControlCenter;

internal sealed class DeveloperGraphForm : Form
{
    private readonly DeveloperTelemetry telemetry;
    private readonly DeveloperTimeline timeline;
    private readonly ListBox eventList = new();
    private readonly System.Windows.Forms.Timer refreshTimer = new() { Interval = 250 };
    private int knownEventCount;

    internal DeveloperGraphForm(DeveloperTelemetry telemetry)
    {
        this.telemetry = telemetry;
        Text = "개발자 보정 이벤트";
        ClientSize = new Size(900, 520);
        MinimumSize = new Size(720, 420);
        BackColor = Color.FromArgb(12, 21, 35);
        ForeColor = Color.FromArgb(223, 235, 249);
        Font = new Font("Gulim", 10F);
        TopMost = true;
        ShowInTaskbar = false;

        var title = new Label
        {
            Dock = DockStyle.Top,
            Height = 54,
            Padding = new Padding(14, 10, 0, 0),
            Text = "보정 타임라인  ·  최근 5분\n초록: 색상 보정   파랑: 마우스 보정   세로선: 상태 변경 이벤트",
            ForeColor = Color.FromArgb(190, 210, 230)
        };
        timeline = new DeveloperTimeline(telemetry) { Dock = DockStyle.Fill };
        eventList.Dock = DockStyle.Right;
        eventList.Width = 330;
        eventList.BackColor = Color.FromArgb(20, 32, 50);
        eventList.ForeColor = ForeColor;
        eventList.BorderStyle = BorderStyle.None;
        eventList.IntegralHeight = false;
        eventList.HorizontalScrollbar = true;
        Controls.Add(timeline);
        Controls.Add(eventList);
        Controls.Add(title);

        refreshTimer.Tick += (_, _) => RefreshTelemetry();
        refreshTimer.Start();
        FormClosing += (_, e) =>
        {
            if (e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
            }
        };
        RefreshTelemetry();
    }

    private void RefreshTelemetry()
    {
        DeveloperEvent[] events = telemetry.GetEvents();
        if (events.Length != knownEventCount)
        {
            eventList.BeginUpdate();
            eventList.Items.Clear();
            foreach (DeveloperEvent item in events.Reverse())
                eventList.Items.Add($"{item.Time:HH:mm:ss.fff}  {item.Message}");
            eventList.EndUpdate();
            knownEventCount = events.Length;
        }
        timeline.Invalidate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) refreshTimer.Dispose();
        base.Dispose(disposing);
    }
}

internal sealed class DeveloperTimeline(DeveloperTelemetry telemetry) : Control
{
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(5);
    private readonly DeveloperTelemetry telemetry = telemetry;

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.Clear(Color.FromArgb(12, 21, 35));
        Rectangle plot = new(80, 28, Math.Max(1, ClientSize.Width - 100), Math.Max(1, ClientSize.Height - 66));
        DateTime end = DateTime.Now;
        DateTime start = end - Window;
        DeveloperSample[] samples = telemetry.GetSamples().Where(sample => sample.Time >= start).ToArray();
        DeveloperEvent[] events = telemetry.GetEvents().Where(item => item.Time >= start).ToArray();

        using var gridPen = new Pen(Color.FromArgb(42, 58, 78));
        using var labelBrush = new SolidBrush(Color.FromArgb(159, 179, 204));
        using var colorBrush = new SolidBrush(Color.FromArgb(55, 196, 145));
        using var mouseBrush = new SolidBrush(Color.FromArgb(67, 145, 235));
        using var eventPen = new Pen(Color.FromArgb(242, 190, 79), 1.5F);
        int colorY = plot.Top + 34;
        int mouseY = plot.Top + 112;
        const int laneHeight = 36;
        e.Graphics.DrawString("색상", Font, labelBrush, 24, colorY + 8);
        e.Graphics.DrawString("마우스", Font, labelBrush, 14, mouseY + 8);

        for (int minute = 0; minute <= 5; minute++)
        {
            float x = plot.Left + plot.Width * minute / 5F;
            e.Graphics.DrawLine(gridPen, x, plot.Top, x, plot.Bottom);
            e.Graphics.DrawString($"-{5 - minute}분", Font, labelBrush, x - 14, plot.Bottom + 6);
        }
        e.Graphics.DrawRectangle(gridPen, plot.Left, colorY, plot.Width, laneHeight);
        e.Graphics.DrawRectangle(gridPen, plot.Left, mouseY, plot.Width, laneHeight);

        for (int i = 0; i < samples.Length; i++)
        {
            DateTime segmentEnd = i + 1 < samples.Length ? samples[i + 1].Time : end;
            float x1 = TimeToX(samples[i].Time, start, plot);
            float x2 = TimeToX(segmentEnd, start, plot);
            float width = Math.Max(1, x2 - x1);
            if (samples[i].ColorEnabled) e.Graphics.FillRectangle(colorBrush, x1, colorY + 1, width, laneHeight - 1);
            if (samples[i].MouseEnabled) e.Graphics.FillRectangle(mouseBrush, x1, mouseY + 1, width, laneHeight - 1);
        }

        foreach (DeveloperEvent item in events)
        {
            float x = TimeToX(item.Time, start, plot);
            e.Graphics.DrawLine(eventPen, x, plot.Top, x, plot.Bottom);
        }

        string status = samples.LastOrDefault()?.Correction ?? "데이터 수집 대기 중";
        e.Graphics.DrawString($"현재 화면 보정: {status}", Font, labelBrush, plot.Left, mouseY + 58);
    }

    private static float TimeToX(DateTime time, DateTime start, Rectangle plot)
    {
        double ratio = Math.Clamp((time - start).TotalSeconds / Window.TotalSeconds, 0, 1);
        return plot.Left + (float)(plot.Width * ratio);
    }
}
