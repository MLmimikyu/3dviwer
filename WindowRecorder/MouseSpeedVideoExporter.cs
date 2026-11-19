using OpenCvSharp;
using CvPoint = OpenCvSharp.Point;

namespace WindowRecorder;

internal static class MouseSpeedVideoExporter
{
    private const double WindowSeconds = 8;

    public static void Export(string inputPath, string outputPath, IReadOnlyList<(double Time, double Speed)> speeds,
        IProgress<int>? progress = null, CancellationToken cancellationToken = default, string speedUnit = "px/s")
    {
        if (speeds.Count == 0) throw new InvalidOperationException("마우스 속도 기록이 없습니다.");
        using var capture = new VideoCapture(inputPath);
        if (!capture.IsOpened()) throw new InvalidOperationException("원본 MP4를 열 수 없습니다.");

        double fps = capture.Fps;
        if (!double.IsFinite(fps) || fps <= 0) fps = 30;
        int width = (int)capture.FrameWidth;
        int height = (int)capture.FrameHeight;
        if (width <= 0 || height <= 0) throw new InvalidOperationException("영상 크기를 읽을 수 없습니다.");
        long frameCount = capture.FrameCount;
        double maxSpeed = Math.Max(100, speeds.Max(x => x.Speed));
        using var writer = new VideoWriter(outputPath, FourCC.MP4V, fps, new OpenCvSharp.Size(width, height));
        if (!writer.IsOpened()) throw new InvalidOperationException("그래프 영상 작성기를 열 수 없습니다.");

        using var frame = new Mat();
        long frameIndex = 0;
        int speedIndex = 0;
        double currentSpeed = 0;
        var orderedSpeeds = speeds.OrderBy(x => x.Time).ToArray();
        var history = new Queue<(double Time, double Speed)>();
        while (capture.Read(frame) && !frame.Empty())
        {
            cancellationToken.ThrowIfCancellationRequested();
            double time = frameIndex / fps;
            while (speedIndex < orderedSpeeds.Length && orderedSpeeds[speedIndex].Time <= time)
            {
                currentSpeed = orderedSpeeds[speedIndex].Speed;
                history.Enqueue(orderedSpeeds[speedIndex]);
                speedIndex++;
            }
            while (history.Count > 0 && time - history.Peek().Time > WindowSeconds) history.Dequeue();

            DrawGraph(frame, time, currentSpeed, maxSpeed, history, speedUnit);
            writer.Write(frame);
            frameIndex++;
            if (frameCount > 0) progress?.Report((int)Math.Clamp(frameIndex * 100 / frameCount, 0, 100));
        }
        progress?.Report(100);
    }

    private static void DrawGraph(Mat frame, double time, double currentSpeed, double maxSpeed,
        IEnumerable<(double Time, double Speed)> history, string speedUnit)
    {
        const int margin = 16;
        int panelWidth = Math.Min(360, frame.Width - margin * 2);
        int panelHeight = Math.Min(180, frame.Height - margin * 2);
        if (panelWidth < 140 || panelHeight < 100) return;
        var panel = new Rect(frame.Width - panelWidth - margin, margin, panelWidth, panelHeight);
        Cv2.Rectangle(frame, panel, new Scalar(18, 18, 18), -1);
        Cv2.Rectangle(frame, panel, new Scalar(235, 235, 235), 1);

        Cv2.PutText(frame, $"Mouse speed  {currentSpeed:0} {speedUnit}", new CvPoint(panel.X + 12, panel.Y + 25),
            HersheyFonts.HersheySimplex, 0.55, new Scalar(255, 255, 255), 1, LineTypes.AntiAlias);

        int left = panel.X + 34;
        int right = panel.Right - 12;
        int top = panel.Y + 42;
        int bottom = panel.Bottom - 20;
        Cv2.Line(frame, new CvPoint(left, top), new CvPoint(left, bottom), new Scalar(130, 130, 130), 1);
        Cv2.Line(frame, new CvPoint(left, bottom), new CvPoint(right, bottom), new Scalar(130, 130, 130), 1);
        Cv2.PutText(frame, $"{maxSpeed:0}", new CvPoint(panel.X + 3, top + 5), HersheyFonts.HersheySimplex, 0.32, new Scalar(190, 190, 190), 1, LineTypes.AntiAlias);
        Cv2.PutText(frame, $"-{WindowSeconds:0}s", new CvPoint(left, panel.Bottom - 4), HersheyFonts.HersheySimplex, 0.32, new Scalar(190, 190, 190), 1, LineTypes.AntiAlias);

        var points = history.Select(sample => new CvPoint(
            (int)Math.Clamp(left + (sample.Time - (time - WindowSeconds)) / WindowSeconds * (right - left), left, right),
            (int)Math.Clamp(bottom - Math.Clamp(sample.Speed / maxSpeed, 0, 1) * (bottom - top), top, bottom)))
            .ToArray();
        if (points.Length >= 2) Cv2.Polylines(frame, new IEnumerable<CvPoint>[] { points }, false, new Scalar(60, 210, 255), 2, LineTypes.AntiAlias);
        else if (points.Length == 1) Cv2.Circle(frame, points[0], 3, new Scalar(60, 210, 255), -1, LineTypes.AntiAlias);
    }
}
