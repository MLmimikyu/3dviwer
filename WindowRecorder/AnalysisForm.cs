using System.Diagnostics;
using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace WindowRecorder;

internal sealed class AnalysisForm : Form
{
    public AnalysisForm(VideoAnalysis analysis)
    {
        Text = "3D 멀미 위험 분석";
        ClientSize = new Size(920, 600);
        MinimumSize = new Size(720, 480);
        StartPosition = FormStartPosition.CenterParent;
        Font = new Font("Segoe UI", 10F);

        var summary = new Label
        {
            AutoSize = true,
            Text = $"평균 위험도  {analysis.AverageRisk:0}/100     최고  {analysis.PeakRisk:0}/100     " +
                   $"인풋렉  {(analysis.EstimatedInputLag.HasValue ? $"{analysis.EstimatedInputLag:0}ms" : "자료 없음")}     " +
                   $"최대 화면 랙  {(analysis.PeakScreenLag.HasValue ? $"{analysis.PeakScreenLag:0}ms" : "감지 안 됨")}",
            Font = new Font(Font.FontFamily, 13, FontStyle.Bold)
        };
        var explanation = new Label
        {
            AutoSize = true,
            ForeColor = Color.DimGray,
            Text = "초록: 낮음  ·  주황: 주의  ·  빨강: 높음    (위험도 55 이상이 이어지는 구간을 표시합니다.)"
        };
        var timeline = new RiskTimeline { Analysis = analysis, Dock = DockStyle.Fill, MinimumSize = new Size(300, 190) };

        var list = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = true };
        list.Columns.Add("위험 구간", 190);
        list.Columns.Add("최고 위험도", 130);
        list.Columns.Add("주요 원인", 420);
        foreach (var segment in analysis.RiskSegments)
        {
            var segmentSamples = analysis.Samples.Where(x => x.TimeSeconds >= segment.StartSeconds && x.TimeSeconds <= segment.EndSeconds).ToArray();
            var causes = GetCauses(segmentSamples);
            list.Items.Add(new ListViewItem(new[]
            {
                $"{FormatTime(segment.StartSeconds)} ~ {FormatTime(segment.EndSeconds)}",
                $"{segment.PeakRisk:0}/100",
                causes
            }));
        }
        if (analysis.RiskSegments.Count == 0)
            list.Items.Add(new ListViewItem(new[] { "뚜렷한 고위험 구간 없음", "-", "-" }));

        var openButton = new Button { Text = "영상 파일 열기", AutoSize = true };
        openButton.Click += (_, _) => Process.Start(new ProcessStartInfo(analysis.FilePath) { UseShellExecute = true });

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(18), RowCount = 5 };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 46));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 54));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.Controls.Add(summary, 0, 0);
        layout.Controls.Add(explanation, 0, 1);
        layout.Controls.Add(timeline, 0, 2);
        layout.Controls.Add(list, 0, 3);
        layout.Controls.Add(openButton, 0, 4);
        Controls.Add(layout);
    }

    private static string GetCauses(IReadOnlyList<AnalysisSample> samples)
    {
        if (samples.Count == 0) return "복합적인 화면 변화";
        var causes = new[]
        {
            ("빠른 화면 이동", samples.Average(x => x.Movement) / 25),
            ("카메라 회전", samples.Average(x => x.Rotation) / 55),
            ("화면 흔들림", samples.Average(x => x.Shake) / 80),
            ("밝기 급변", samples.Average(x => x.BrightnessChange) / 55),
            ("높은 인풋렉", samples.Where(x => x.InputLagMilliseconds.HasValue).Select(x => x.InputLagMilliseconds!.Value / 250).DefaultIfEmpty(0).Average()),
            ("화면 멈춤/프레임 랙", samples.Where(x => x.ScreenLagMilliseconds.HasValue).Select(x => x.ScreenLagMilliseconds!.Value / 500).DefaultIfEmpty(0).Average())
        };
        return string.Join(", ", causes.OrderByDescending(x => x.Item2).Take(2).Where(x => x.Item2 > 0.2).Select(x => x.Item1).DefaultIfEmpty("복합적인 화면 변화"));
    }

    internal static string FormatTime(double seconds) => TimeSpan.FromSeconds(Math.Max(0, seconds)).ToString(seconds >= 3600 ? @"hh\:mm\:ss" : @"mm\:ss");
}

internal sealed class RiskTimeline : Control
{
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public VideoAnalysis? Analysis { get; init; }

    public RiskTimeline()
    {
        DoubleBuffered = true;
        BackColor = Color.White;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (Analysis is null || Analysis.Samples.Count == 0) return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var plot = new Rectangle(48, 18, Math.Max(1, Width - 66), Math.Max(1, Height - 56));
        using var gridPen = new Pen(Color.Gainsboro);
        for (int risk = 0; risk <= 100; risk += 25)
        {
            float y = plot.Bottom - plot.Height * risk / 100f;
            e.Graphics.DrawLine(gridPen, plot.Left, y, plot.Right, y);
            e.Graphics.DrawString(risk.ToString(), Font, Brushes.Gray, 5, y - 8);
        }

        var points = Analysis.Samples.Select(x => new PointF(
            plot.Left + (float)(x.TimeSeconds / Math.Max(0.1, Analysis.DurationSeconds) * plot.Width),
            plot.Bottom - (float)(x.Risk / 100 * plot.Height))).ToArray();
        for (int i = 1; i < points.Length; i++)
        {
            double risk = Analysis.Samples[i].Risk;
            using var pen = new Pen(risk >= 70 ? Color.Crimson : risk >= 40 ? Color.DarkOrange : Color.SeaGreen, 3);
            e.Graphics.DrawLine(pen, points[i - 1], points[i]);
        }
        e.Graphics.DrawRectangle(Pens.Gray, plot);
        e.Graphics.DrawString("0:00", Font, Brushes.Gray, plot.Left, plot.Bottom + 5);
        string end = AnalysisForm.FormatTime(Analysis.DurationSeconds);
        var endSize = e.Graphics.MeasureString(end, Font);
        e.Graphics.DrawString(end, Font, Brushes.Gray, plot.Right - endSize.Width, plot.Bottom + 5);
    }
}
