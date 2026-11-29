using OpenCvSharp;

namespace WindowRecorder;

/// <summary>Collects low-resolution frame pairs from sustained mouse-look runs.</summary>
internal sealed class FovLookSegments(FovLookRecording look) : IDisposable
{
    private const int DownsampleWidth = 384;
    private const int MinimumTracks = 24;
    private const int MaximumAttempts = 160;
    private const int MaximumPairsPerSegment = 16;
    private const double MouseTimingTolerance = 0.04;
    private const double MovementTimingTolerance = 0.20;

    private readonly List<FovFramePair> pairs = new();
    private readonly List<FovFramePair> segment = new();
    private readonly Mat lowPrevious = new();
    private readonly Mat lowCurrent = new();
    private int lookIndex;
    private int exclusionIndex;
    private int attempts;
    private int width;
    private int height;
    private double segmentStart;
    private double segmentEnd;

    internal void Observe(Mat previous, Mat current, double from, double to, double visualDifference)
    {
        if (pairs.Count >= FovNativeEstimator.MaxPairs || attempts >= MaximumAttempts) return;
        if (visualDifference < 0.65 || !HasMouseLook(from, to) || previous.Size() != current.Size() ||
            current.Width < 160 || current.Height < 90)
        {
            CommitSegment();
            return;
        }

        int pairWidth = Math.Min(current.Width, DownsampleWidth);
        int pairHeight = Math.Max(1, (int)Math.Round(current.Height * (double)pairWidth / current.Width));
        if (width > 0 && (pairWidth != width || pairHeight != height))
        {
            CommitSegment();
            return;
        }
        width = pairWidth;
        height = pairHeight;
        attempts++;

        var size = new OpenCvSharp.Size(width, height);
        Cv2.Resize(previous, lowPrevious, size, 0, 0, InterpolationFlags.Area);
        Cv2.Resize(current, lowCurrent, size, 0, 0, InterpolationFlags.Area);
        if (TrackPair(lowPrevious, lowCurrent) is not { } pair)
        {
            CommitSegment();
            return;
        }

        if (segment.Count == 0) segmentStart = from;
        segmentEnd = to;
        if (segment.Count < MaximumPairsPerSegment) segment.Add(pair);
        if (segment.Count == MaximumPairsPerSegment) CommitSegment();
    }

    internal Task<FovPrediction?> PredictAsync(CancellationToken cancellationToken)
    {
        CommitSegment();
        return FovNativeEstimator.PredictAsync(width, height, pairs, cancellationToken);
    }

    private void CommitSegment()
    {
        if (segment.Count >= 3 && segmentEnd - segmentStart >= 0.23)
        {
            int available = FovNativeEstimator.MaxPairs - pairs.Count;
            pairs.AddRange(segment.Take(available));
        }
        segment.Clear();
    }

    private bool HasMouseLook(double from, double to)
    {
        while (exclusionIndex < look.Exclusions.Length && look.Exclusions[exclusionIndex] < from - MovementTimingTolerance)
            exclusionIndex++;
        if (exclusionIndex < look.Exclusions.Length && look.Exclusions[exclusionIndex] <= to + MovementTimingTolerance)
            return false;

        while (lookIndex < look.Samples.Length && look.Samples[lookIndex].End < from - MouseTimingTolerance)
            lookIndex++;
        double horizontal = 0, vertical = 0, delta = 0;
        int section = -1;
        for (int i = lookIndex; i < look.Samples.Length && look.Samples[i].Start <= to + MouseTimingTolerance; i++)
        {
            var sample = look.Samples[i];
            if (sample.MovementHeld || (section >= 0 && section != sample.Section)) return false;
            section = sample.Section;
            horizontal += sample.Horizontal;
            vertical += sample.Vertical;
            delta += sample.DeltaX;
        }
        return horizontal >= 8 && horizontal >= 2.5 * vertical && Math.Abs(delta) >= 0.72 * horizontal;
    }

    private static FovFramePair? TrackPair(Mat previous, Mat current)
    {
        var features = Cv2.GoodFeaturesToTrack(previous, 180, 0.01, 6, null!, 3, false, 0.04);
        if (features.Length < MinimumTracks) return null;

        var tracked = Track(previous, current, features, out var flags, out var error);
        var candidatesFrom = new List<Point2f>();
        var candidatesTo = new List<Point2f>();
        for (int i = 0; i < features.Length; i++)
        {
            if (flags[i] == 0 || !float.IsFinite(error[i]) || error[i] > 26 ||
                !Inside(features[i], current) || !Inside(tracked[i], current) ||
                Math.Abs(tracked[i].X - features[i].X) > current.Width * 0.20 ||
                Math.Abs(tracked[i].Y - features[i].Y) > current.Height * 0.13)
                continue;
            candidatesFrom.Add(features[i]);
            candidatesTo.Add(tracked[i]);
        }
        if (candidatesFrom.Count < MinimumTracks) return null;

        var backward = Track(current, previous, candidatesTo.ToArray(), out flags, out _);
        var source = new List<Point2f>();
        var destination = new List<Point2f>();
        for (int i = 0; i < candidatesFrom.Count; i++)
        {
            var difference = backward[i] - candidatesFrom[i];
            if (flags[i] == 0 || !(difference.X * difference.X + difference.Y * difference.Y <= 1.44))
                continue;
            source.Add(candidatesFrom[i]);
            destination.Add(candidatesTo[i]);
        }
        if (source.Count < MinimumTracks ||
            source.Max(point => point.X) - source.Min(point => point.X) < current.Width * 0.56)
            return null;

        var horizontal = source.Select((point, i) => destination[i].X - point.X).Order().ToArray();
        var vertical = source.Select((point, i) => destination[i].Y - point.Y).Order().ToArray();
        float horizontalMedian = horizontal[horizontal.Length / 2];
        float verticalMedian = vertical[vertical.Length / 2];
        if (Math.Abs(horizontalMedian) < current.Width * 0.013 ||
            Math.Abs(verticalMedian) > Math.Max(1.5, Math.Abs(horizontalMedian) * 0.25) ||
            horizontal.Count(delta => delta * Math.Sign(horizontalMedian) >= 1) < 0.72 * source.Count)
            return null;
        return new FovFramePair(source.ToArray(), destination.ToArray());
    }

    private static Point2f[] Track(Mat from, Mat to, Point2f[] source, out byte[] status, out float[] errors)
    {
        Point2f[] target = [];
        Cv2.CalcOpticalFlowPyrLK(from, to, source, ref target, out status, out errors,
            new OpenCvSharp.Size(21, 21), 3, new TermCriteria(CriteriaTypes.Count | CriteriaTypes.Eps, 25, 0.02),
            OpticalFlowFlags.None, 0.0001);
        return target;
    }

    private static bool Inside(Point2f point, Mat frame) =>
        point.X >= 4 && point.X < frame.Width - 4 && point.Y >= 4 && point.Y < frame.Height - 4;

    public void Dispose()
    {
        lowPrevious.Dispose();
        lowCurrent.Dispose();
    }
}
