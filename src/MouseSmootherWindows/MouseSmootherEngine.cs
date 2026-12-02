using System.Diagnostics;
using System.Runtime.InteropServices;
using MotionSickness.Common;

namespace MouseSmootherWindows;

internal sealed class MouseSmootherEngine : IDisposable
{
    private const int OutputFrequency = 240;
    private const double OutputIntervalSeconds = 1.0 / OutputFrequency;
    private const double MaxCatchUpSeconds = 1.0 / 60.0;
    private const double MaxBudgetSeconds = 1.0 / 120.0;
    private const double RightDiagnosticSpeed = 500;

    private readonly object sync = new();
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private readonly CancellationTokenSource cancellation = new();
    private readonly Thread outputThread;
    private readonly RawMouseInputListener rawInputListener;
    private double pendingX;
    private double pendingY;
    private double speedBudget;
    private double lastBudgetTime;
    private double lastPhysicalInputTime;
    private double outputSpeed;
    private double rightDiagnosticRemaining;
    private double maxSpeed = 5000;
    private int sensitivity = 100;
    private int smoothing;
    private IntPtr targetWindow;
    private volatile bool active;
    private volatile bool outputFailed;

    public bool IsActive => active;
    public bool OutputFailed => outputFailed;
    public int MaximumSpeed => (int)Math.Round(MaxSpeed);
    public int Smoothing
    {
        get { lock (sync) return smoothing; }
        set { lock (sync) smoothing = Math.Clamp(value, 0, 100); }
    }
    public int Sensitivity
    {
        get { lock (sync) return sensitivity; }
        set { lock (sync) sensitivity = Math.Clamp(value, 10, 300); }
    }

    public double MaxSpeed
    {
        get { lock (sync) return maxSpeed; }
        set
        {
            lock (sync)
            {
                maxSpeed = Math.Clamp(value, 50, 20000);
                speedBudget = 0;
                outputSpeed = Math.Min(outputSpeed, maxSpeed);
                lastBudgetTime = clock.Elapsed.TotalSeconds;
            }
        }
    }

    public IntPtr TargetWindow
    {
        get { lock (sync) return targetWindow; }
        set
        {
            lock (sync)
            {
                targetWindow = value;
                ClearPending();
                rightDiagnosticRemaining = 0;
                lastBudgetTime = clock.Elapsed.TotalSeconds;
                lastPhysicalInputTime = lastBudgetTime;
            }
        }
    }

    public MouseSmootherEngine(Action<int, int> observeRawMouseMove)
    {
        rawInputListener = new RawMouseInputListener((dx, dy) =>
        {
            observeRawMouseMove(dx, dy);
            OnRelativeMouseMove(dx, dy);
        });
        lastBudgetTime = clock.Elapsed.TotalSeconds;
        NativeMethods.BeginHighResolutionTimer();
        outputThread = new Thread(OutputLoop)
        {
            IsBackground = true,
            Name = "Mouse smoother output",
            Priority = ThreadPriority.AboveNormal
        };
        outputThread.Start();
    }

    public void Start()
    {
        lock (sync)
        {
            if (targetWindow == IntPtr.Zero || !NativeMethods.IsWindow(targetWindow))
                throw new InvalidOperationException("먼저 보정할 게임 창을 선택하세요.");
            ClearPending();
            rightDiagnosticRemaining = 0;
            outputFailed = false;
            lastBudgetTime = clock.Elapsed.TotalSeconds;
            lastPhysicalInputTime = lastBudgetTime;
            active = true;
        }
    }

    public void Stop()
    {
        int releaseX;
        int releaseY;
        IntPtr destination;
        lock (sync)
        {
            active = false;
            destination = targetWindow;
            releaseX = (int)Math.Round(pendingX, MidpointRounding.AwayFromZero);
            releaseY = (int)Math.Round(pendingY, MidpointRounding.AwayFromZero);
            ClearPending();
            rightDiagnosticRemaining = 0;
            lastBudgetTime = clock.Elapsed.TotalSeconds;
            lastPhysicalInputTime = lastBudgetTime;
        }
        if (releaseX != 0 || releaseY != 0) EmitMovement(releaseX, releaseY, destination);
    }

    public void StartRightwardDiagnostic()
    {
        lock (sync)
        {
            if (!active || targetWindow == IntPtr.Zero || !NativeMethods.IsWindow(targetWindow))
                throw new InvalidOperationException("창을 선택하고 보정을 시작한 뒤 테스트하세요.");
            rightDiagnosticRemaining = 1.0;
        }
    }

    private void OnRelativeMouseMove(int dx, int dy)
    {
        int cancelX = 0;
        int cancelY = 0;
        IntPtr destination = IntPtr.Zero;
        bool directLowLatencyPath = false;

        lock (sync)
        {
            double now = clock.Elapsed.TotalSeconds;
            double inputElapsed = Math.Clamp(now - lastPhysicalInputTime, 0.0005, MaxCatchUpSeconds);
            lastPhysicalInputTime = now;
            if (!active || !IsTargetForeground())
            {
                speedBudget = 0;
                outputSpeed = 0;
                lastBudgetTime = now;
                return;
            }

            RefillBudget(now);
            destination = targetWindow;
            double inputDistance = Math.Sqrt((double)dx * dx + (double)dy * dy);
            if (inputDistance <= 0) return;

            // At 0% smoothing, apply sensitivity and the speed cap immediately
            // on the physical input path. Cancelling every packet and replaying
            // it at 240 Hz quantizes camera motion and feels like input stutter.
            double queuedDistance = Math.Sqrt(pendingX * pendingX + pendingY * pendingY);
            if (smoothing == 0 && queuedDistance < 0.5)
            {
                double scale = sensitivity / 100.0;
                // Reuse unused allowance from earlier packets. Limiting every
                // packet to maxSpeed * packetInterval discards short bursts when
                // a high-polling mouse delivers several packets close together,
                // which makes the whole camera motion feel artificially slow.
                double allowedDistance = Math.Max(speedBudget, maxSpeed * inputElapsed);
                double desiredDistance = Math.Min(inputDistance * scale, allowedDistance);
                double desiredRatio = desiredDistance / inputDistance;
                cancelX = (int)Math.Round(dx * (desiredRatio - 1), MidpointRounding.AwayFromZero);
                cancelY = (int)Math.Round(dy * (desiredRatio - 1), MidpointRounding.AwayFromZero);
                speedBudget = Math.Max(0, speedBudget - desiredDistance);
                outputSpeed = 0;
                directLowLatencyPath = true;
            }
            else
            {
                // The game already received the physical input. Cancel it and
                // queue one corrected copy for smoothed or scaled playback.
                cancelX = -dx;
                cancelY = -dy;
            }
        }

        if (directLowLatencyPath)
        {
            if ((cancelX != 0 || cancelY != 0) && !EmitMovement(cancelX, cancelY, destination))
                outputFailed = true;
            return;
        }

        if (!EmitMovement(cancelX, cancelY, destination))
        {
            // If compensation was rejected (for example by UIPI), replaying the
            // queued amount would double the original movement.
            outputFailed = true;
            return;
        }

        bool releaseImmediately;
        lock (sync)
        {
            releaseImmediately = !active || targetWindow != destination;
            if (!releaseImmediately)
            {
                double scale = sensitivity / 100.0;
                pendingX += -cancelX * scale;
                pendingY += -cancelY * scale;
            }
        }
        if (releaseImmediately) EmitMovement(-cancelX, -cancelY, destination);
    }

    private void OutputLoop()
    {
        double previousTime = clock.Elapsed.TotalSeconds;
        double nextTick = previousTime;

        while (!cancellation.IsCancellationRequested)
        {
            double now = clock.Elapsed.TotalSeconds;
            double deltaTime = Math.Clamp(now - previousTime, 0, MaxCatchUpSeconds);
            previousTime = now;
            int outputX = 0;
            int outputY = 0;
            IntPtr destination = IntPtr.Zero;

            lock (sync)
            {
                if (active && IsTargetForeground())
                {
                    RefillBudget(now);
                    if (rightDiagnosticRemaining > 0)
                    {
                        double testTime = Math.Min(deltaTime, rightDiagnosticRemaining);
                        pendingX += RightDiagnosticSpeed * testTime;
                        rightDiagnosticRemaining -= testTime;
                    }

                    destination = targetWindow;
                    double distance = Math.Sqrt(pendingX * pendingX + pendingY * pendingY);
                    if (distance > 0)
                    {
                        if (smoothing == 0) outputSpeed = maxSpeed;
                        else
                        {
                            double smoothingSeconds = 0.02 + smoothing / 100.0 * 0.18;
                            double response = 1 - Math.Exp(-deltaTime / smoothingSeconds);
                            outputSpeed += (maxSpeed - outputSpeed) * response;
                        }
                    }
                    else outputSpeed = 0;

                    if (distance >= 1 && speedBudget >= 1)
                    {
                        double freshBudget = outputSpeed * deltaTime;
                        double maxStep = Math.Min(speedBudget, Math.Max(1, freshBudget));
                        double targetDistance = Math.Min(distance, maxStep);
                        double ratio = targetDistance / distance;
                        outputX = (int)Math.Round(pendingX * ratio, MidpointRounding.AwayFromZero);
                        outputY = (int)Math.Round(pendingY * ratio, MidpointRounding.AwayFromZero);

                        double outputDistance = Math.Sqrt((double)outputX * outputX + (double)outputY * outputY);
                        if (outputDistance > targetDistance || outputDistance > distance)
                        {
                            outputX = (int)Math.Truncate(pendingX * ratio);
                            outputY = (int)Math.Truncate(pendingY * ratio);
                            outputDistance = Math.Sqrt((double)outputX * outputX + (double)outputY * outputY);
                        }

                        if (outputX == 0 && outputY == 0 && targetDistance >= 1)
                        {
                            if (Math.Abs(pendingX) >= Math.Abs(pendingY)) outputX = Math.Sign(pendingX);
                            else outputY = Math.Sign(pendingY);
                            outputDistance = 1;
                        }

                        if (outputDistance > 0)
                        {
                            pendingX -= outputX;
                            pendingY -= outputY;
                            speedBudget = Math.Max(0, speedBudget - outputDistance);
                        }
                    }
                }
                else
                {
                    speedBudget = 0;
                    outputSpeed = 0;
                    lastBudgetTime = now;
                }
            }

            if ((outputX != 0 || outputY != 0) && !EmitMovement(outputX, outputY, destination))
            {
                lock (sync)
                {
                    pendingX += outputX;
                    pendingY += outputY;
                    speedBudget += Math.Sqrt((double)outputX * outputX + (double)outputY * outputY);
                    outputFailed = true;
                }
            }
            nextTick += OutputIntervalSeconds;
            if (clock.Elapsed.TotalSeconds - nextTick > MaxCatchUpSeconds)
                nextTick = clock.Elapsed.TotalSeconds + OutputIntervalSeconds;
            WaitForNextTick(nextTick);
        }
    }

    private void WaitForNextTick(double targetTime)
    {
        while (!cancellation.IsCancellationRequested)
        {
            double remaining = targetTime - clock.Elapsed.TotalSeconds;
            if (remaining <= 0) return;
            if (remaining > 0.002) Thread.Sleep(1);
            else Thread.SpinWait(32);
        }
    }

    private void RefillBudget(double now)
    {
        double elapsed = Math.Clamp(now - lastBudgetTime, 0, MaxCatchUpSeconds);
        lastBudgetTime = now;
        speedBudget = Math.Min(maxSpeed * MaxBudgetSeconds, speedBudget + maxSpeed * elapsed);
    }

    private bool IsTargetForeground() =>
        targetWindow != IntPtr.Zero && NativeMethods.IsWindow(targetWindow) &&
        NativeMethods.GetForegroundWindow() == targetWindow;

    private void ClearPending()
    {
        pendingX = 0;
        pendingY = 0;
        speedBudget = 0;
        outputSpeed = 0;
    }

    private static bool EmitMovement(int x, int y, IntPtr destination)
    {
        if ((x == 0 && y == 0) || destination == IntPtr.Zero ||
            !NativeMethods.IsWindow(destination) || NativeMethods.GetForegroundWindow() != destination)
        {
            return false;
        }

        var input = new NativeMethods.Input
        {
            Type = NativeMethods.InputMouse,
            Mouse = new NativeMethods.MouseInput
            {
                Dx = x,
                Dy = y,
                Flags = NativeMethods.MouseEventMove,
                ExtraInfo = new UIntPtr(RawMouseInputListener.SyntheticMouseTag)
            }
        };
        return NativeMethods.SendInput(1, [input], Marshal.SizeOf<NativeMethods.Input>()) == 1;
    }

    public void Dispose()
    {
        Stop();
        cancellation.Cancel();
        rawInputListener.Dispose();
        outputThread.Join(500);
        NativeMethods.EndHighResolutionTimer();
        cancellation.Dispose();
    }
}
