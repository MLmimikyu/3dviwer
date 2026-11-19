namespace WindowRecorder;

internal sealed class LookSegmentDetector(RecordingLookInput input)
{
    private const double MaxPauseSeconds = 0.3;
    private const double MinSegmentSeconds = 0.4;
    private const double TimeToleranceSeconds = 0.000001;
    private readonly MouseMovement[] moves = input.MouseMoves;
    private readonly MovementInterval[] movementIntervals = input.MovementIntervals;
    private readonly List<LookSegment> segments = new();
    private int moveIndex;
    private int intervalIndex;
    private double? start;
    private double lastPanTime;
    private bool turnedLeft;
    private bool turnedRight;

    public double? AddFrame(double time, double frameInterval, double panX, double panY, int frameWidth)
    {
        double frameStart = Math.Max(0, time - frameInterval);
        double deltaX = 0;
        double horizontalDistance = 0;
        double verticalDistance = 0;
        double distance = 0;
        while (moveIndex < moves.Length && moves[moveIndex].TimeSeconds <= time)
        {
            MouseMovement move = moves[moveIndex++];
            if (move.TimeSeconds < frameStart) continue;
            deltaX += move.DeltaX;
            horizontalDistance += move.HorizontalDistance;
            verticalDistance += move.VerticalDistance;
            distance += move.Distance;
        }

        while (intervalIndex < movementIntervals.Length && movementIntervals[intervalIndex].EndSeconds <= frameStart)
            intervalIndex++;
        bool translating = intervalIndex < movementIntervals.Length && movementIntervals[intervalIndex].StartSeconds < time;
        if (start.HasValue && (translating || time - lastPanTime > MaxPauseSeconds + TimeToleranceSeconds))
            CloseSegment();

        bool sidewaysInput = Math.Abs(deltaX) >= 2 &&
            Math.Abs(deltaX) >= horizontalDistance * 0.5 && horizontalDistance >= verticalDistance * 1.5;
        bool sidewaysImage = Math.Abs(panX) >= Math.Max(0.5, frameWidth * 0.0015) && Math.Abs(panX) >= Math.Abs(panY) * 1.5;
        if (!translating && sidewaysInput && sidewaysImage)
        {
            start ??= frameStart;
            lastPanTime = time;
            turnedLeft |= deltaX < 0;
            turnedRight |= deltaX > 0;
        }
        return distance > 0 ? distance / frameInterval : null;
    }

    public IReadOnlyList<LookSegment> Complete()
    {
        CloseSegment();
        return segments;
    }

    private void CloseSegment()
    {
        if (start is double from && lastPanTime - from + TimeToleranceSeconds >= MinSegmentSeconds)
        {
            string direction = turnedLeft && turnedRight ? "left-right" : turnedLeft ? "left" : "right";
            segments.Add(new LookSegment(from, lastPanTime, direction, ClipPath: null));
        }
        start = null;
        turnedLeft = false;
        turnedRight = false;
    }
}
