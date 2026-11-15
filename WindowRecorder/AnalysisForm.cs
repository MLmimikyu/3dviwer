using System.Diagnostics;
using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Text.Json;

namespace WindowRecorder;

internal sealed class AnalysisForm : Form
{
    private readonly ToolTip analysisToolTip = new();

    public AnalysisForm(VideoAnalysis analysis)
    {
        Text = "3D 멀미 위험 분석";
        ClientSize = new Size(980, 700);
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
            Text = "초록: 낮음  ·  주황: 주의  ·  빨강: 높음    그래프를 클릭하면 해당 시간의 수치를 볼 수 있습니다."
        };
        var stats = new Label
        {
            AutoSize = true,
            ForeColor = Color.FromArgb(55, 55, 55),
            Text = $"영상 밝기 평균/분산 {analysis.AverageBrightness:0.0} / {analysis.BrightnessVariance:0.0} (luma 0–255)   ·   " +
                   $"B {analysis.AverageBlue:0.0}/{analysis.BlueVariance:0.0}  G {analysis.AverageGreen:0.0}/{analysis.GreenVariance:0.0}  R {analysis.AverageRed:0.0}/{analysis.RedVariance:0.0}   ·   " +
                   (analysis.MouseSpeedSampleCount > 0
                       ? $"마우스 기록 감지 · 속도 평균/분산 {analysis.AverageMouseSpeed:0.0} px/s / {analysis.MouseSpeedVariance:0.0} (px/s)² (n={analysis.MouseSpeedSampleCount})"
                       : "마우스 기록 없음 · 마우스 분석을 건너뜀")
        };
        analysisToolTip.SetToolTip(stats, "Rec. 601 luma. 프레임 중앙 90%를 96px 너비로 축소해 계산하고, 가장 어두운/밝은 픽셀 각 5%를 제외한 평균입니다.");
        var timeline = new RiskTimeline { Analysis = analysis, Dock = DockStyle.Fill, MinimumSize = new Size(300, 190) };
        var selectedTime = new Label
        {
            AutoSize = true,
            ForeColor = Color.FromArgb(35, 75, 135),
            Font = new Font(Font, FontStyle.Bold),
            Text = "선택 시간: 그래프를 클릭하세요"
        };
        timeline.SampleSelected += sample =>
        {
            string inputLag = sample.InputLagMilliseconds.HasValue ? $" · 인풋렉 {sample.InputLagMilliseconds:0}ms" : "";
            string screenLag = sample.ScreenLagMilliseconds.HasValue ? $" · 화면 랙 {sample.ScreenLagMilliseconds:0}ms" : "";
            selectedTime.Text = $"선택 시간 {FormatPreciseTime(sample.TimeSeconds)} · 위험도 {sample.Risk:0}/100" + inputLag + screenLag;
        };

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
        var exportButton = new Button { Text = "마우스 속도 그래프 영상 만들기", AutoSize = true, Enabled = analysis.MouseSpeedSampleCount > 0 };
        exportButton.Click += async (_, _) =>
        {
            using var dialog = new SaveFileDialog
            {
                Filter = "MP4 동영상 (*.mp4)|*.mp4",
                DefaultExt = "mp4",
                AddExtension = true,
                FileName = Path.GetFileNameWithoutExtension(analysis.FilePath) + "_speed-graph.mp4",
                InitialDirectory = Path.GetDirectoryName(analysis.FilePath),
                OverwritePrompt = true
            };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            var sidecar = analysis.FilePath + ".mouse-speed.json";
            if (!File.Exists(sidecar))
            {
                MessageBox.Show(this, "이 영상 옆에서 마우스 속도 기록 파일을 찾지 못했습니다.", "속도 기록 없음", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            IReadOnlyList<(double Time, double Speed)>? speeds;
            try { speeds = JsonSerializer.Deserialize<(double Time, double Speed)[]>(File.ReadAllText(sidecar), new JsonSerializerOptions { IncludeFields = true }); }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"마우스 속도 기록을 읽지 못했습니다.\n\n{ex.Message}", "기록 읽기 실패", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            if (speeds is null || speeds.Count == 0)
            {
                MessageBox.Show(this, "마우스 속도 기록이 비어 있습니다.", "속도 기록 없음", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            exportButton.Enabled = false;
            exportButton.Text = "그래프 영상 만드는 중…";
            try
            {
                await Task.Run(() => MouseSpeedVideoExporter.Export(analysis.FilePath, dialog.FileName, speeds));
                MessageBox.Show(this, $"속도 그래프 영상을 저장했습니다.\n\n{dialog.FileName}", "완료", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"그래프 영상을 만들지 못했습니다.\n\n{ex.Message}", "내보내기 실패", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                exportButton.Enabled = true;
                exportButton.Text = "마우스 속도 그래프 영상 만들기";
            }
        };
        var actions = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = false };
        actions.Controls.Add(openButton);
        actions.Controls.Add(exportButton);

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(18), RowCount = 7 };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 46));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 54));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.Controls.Add(summary, 0, 0);
        layout.Controls.Add(explanation, 0, 1);
        layout.Controls.Add(selectedTime, 0, 2);
        layout.Controls.Add(stats, 0, 3);
        layout.Controls.Add(timeline, 0, 4);
        layout.Controls.Add(list, 0, 5);
        layout.Controls.Add(actions, 0, 6);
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
            ("화면 멈춤/프레임 랙", samples.Where(x => x.ScreenLagMilliseconds.HasValue).Select(x => x.ScreenLagMilliseconds!.Value / 500).DefaultIfEmpty(0).Average()),
            ("반복 급변/누적 자극", samples.Average(x => x.RepeatedMotionScore) / 100)
        };
        return string.Join(", ", causes.OrderByDescending(x => x.Item2).Take(2).Where(x => x.Item2 > 0.2).Select(x => x.Item1).DefaultIfEmpty("복합적인 화면 변화"));
    }

    internal static string FormatTime(double seconds) => TimeSpan.FromSeconds(Math.Max(0, seconds)).ToString(seconds >= 3600 ? @"hh\:mm\:ss" : @"mm\:ss");
    internal static string FormatPreciseTime(double seconds) => TimeSpan.FromSeconds(Math.Max(0, seconds)).ToString(seconds >= 3600 ? @"hh\:mm\:ss\.ff" : @"mm\:ss\.ff");
}

internal sealed class RiskTimeline : Control
{
    private AnalysisSample? selectedSample;

    public event Action<AnalysisSample>? SampleSelected;

    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public VideoAnalysis? Analysis { get; init; }

    public RiskTimeline()
    {
        DoubleBuffered = true;
        BackColor = Color.White;
        Cursor = Cursors.Hand;
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (Analysis is null || Analysis.Samples.Count == 0) return;
        Rectangle plot = GetPlotRectangle();
        if (!plot.Contains(e.Location)) return;

        double clickedTime = Math.Clamp((e.X - plot.Left) / (double)plot.Width, 0, 1) * Analysis.DurationSeconds;
        selectedSample = Analysis.Samples.MinBy(sample => Math.Abs(sample.TimeSeconds - clickedTime));
        if (selectedSample is not null)
        {
            SampleSelected?.Invoke(selectedSample);
            Invalidate();
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (Analysis is null || Analysis.Samples.Count == 0) return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        Rectangle plot = GetPlotRectangle();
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

        if (selectedSample is not null)
        {
            float x = plot.Left + (float)(selectedSample.TimeSeconds / Math.Max(0.1, Analysis.DurationSeconds) * plot.Width);
            float y = plot.Bottom - (float)(selectedSample.Risk / 100 * plot.Height);
            using var markerPen = new Pen(Color.RoyalBlue, 2) { DashStyle = DashStyle.Dash };
            e.Graphics.DrawLine(markerPen, x, plot.Top, x, plot.Bottom);
            e.Graphics.FillEllipse(Brushes.RoyalBlue, x - 5, y - 5, 10, 10);

            string label = $"{AnalysisForm.FormatPreciseTime(selectedSample.TimeSeconds)}  위험도 {selectedSample.Risk:0}";
            SizeF labelSize = e.Graphics.MeasureString(label, Font);
            float boxX = Math.Clamp(x - labelSize.Width / 2 - 6, plot.Left, plot.Right - labelSize.Width - 12);
            float boxY = Math.Max(plot.Top, y - labelSize.Height - 16);
            var box = new RectangleF(boxX, boxY, labelSize.Width + 12, labelSize.Height + 8);
            using var boxBrush = new SolidBrush(Color.FromArgb(235, 255, 255, 255));
            e.Graphics.FillRectangle(boxBrush, box);
            e.Graphics.DrawRectangle(Pens.RoyalBlue, Rectangle.Round(box));
            e.Graphics.DrawString(label, Font, Brushes.MidnightBlue, box.X + 6, box.Y + 4);
        }
    }

    private Rectangle GetPlotRectangle() => new(48, 18, Math.Max(1, Width - 66), Math.Max(1, Height - 56));
}
