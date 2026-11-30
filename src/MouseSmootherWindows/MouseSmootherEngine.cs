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
    private const double GainResetSeconds = 0.15;
    private const double RightDiagnosticSpeed = 500;

    private readonly object sync = new();
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private readonly CancellationTokenSource cancellation = new();
    private readonly AutoResetEvent diagnosticWake = new(false);
    private readonly Thread outputThread;
    private readonly RawMouseInputListener rawInputListener;
    private double diagnosticPending;
    private double speedBudget;
    private double lastBudgetTime;
    private double lastPhysicalInputTime;
    private double? previousGain;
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
        set
        {
            lock (sync)
            {
                sensitivity = Math.Clamp(value, 10, 300);
                previousGain = null;
            }
        }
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
                previousGain = null;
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
        lock (sync)
        {
            active = false;
            ClearPending();
            rightDiagnosticRemaining = 0;
            lastBudgetTime = clock.Elapsed.TotalSeconds;
            lastPhysicalInputTime = lastBudgetTime;
        }
    }

    public void StartRightwardDiagnostic()
    {
        lock (sync)
        {
            if (!active || targetWindow == IntPtr.Zero || !NativeMethods.IsWindow(targetWindow))
                throw new InvalidOperationException("창을 선택하고 보정을 시작한 뒤 테스트하세요.");
            rightDiagnosticRemaining = 1.0;
            diagnosticWake.Set();
        }
    }

    private void OnRelativeMouseMove(int dx, int dy)
    {
        int correctionX;
        int correctionY;
        IntPtr destination;

        lock (sync)
        {
            double now = clock.Elapsed.TotalSeconds;
            double inputGap = now - lastPhysicalInputTime;
            lastPhysicalInputTime = now;
            if (!active || !IsTargetForeground())
            {
                speedBudget = 0;
                previousGain = null;
                lastBudgetTime = now;
                return;
            }

            RefillBudget(now);
            destination = targetWindow;
            double inputDistance = Math.Sqrt((double)dx * dx + (double)dy * dy);
            if (inputDistance <= 0) return;

            double inputElapsed = Math.Clamp(inputGap, 0.0005, MaxCatchUpSeconds);
            double allowedDistance = Math.Max(speedBudget, maxSpeed * inputElapsed);
            double gain = Math.Min(sensitivity / 100.0, allowedDistance / inputDistance);
            // Apply the cap immediately. Smooth the return to normal gain as
            // the mouse slows, without cancelling and replaying the movement.
            if (smoothing > 0 && inputGap < GainResetSeconds && previousGain is double prior && gain > prior)
            {
                double smoothingSeconds = 0.02 + smoothing / 100.0 * 0.18;
                gain = prior + (gain - prior) * (1 - Math.Exp(-inputElapsed / smoothingSeconds));
            }
            previousGain = gain;

            int correctedX = (int)Math.Round(dx * gain, MidpointRounding.AwayFromZero);
            int correctedY = (int)Math.Round(dy * gain, MidpointRounding.AwayFromZero);
            double correctedDistance = Math.Sqrt((double)correctedX * correctedX + (double)correctedY * correctedY);
            if (correctedDistance > allowedDistance)
            {
                correctedX = (int)(dx * gain);
                correctedY = (int)(dy * gain);
                correctedDistance = Math.Sqrt((double)correctedX * correctedX + (double)correctedY * correctedY);
            }
            correctionX = correctedX - dx;
            correctionY = correctedY - dy;
            speedBudget = Math.Max(0, speedBudget - correctedDistance);
        }

        if ((correctionX != 0 || correctionY != 0) && !EmitMovement(correctionX, correctionY, destination))
            outputFailed = true;
    }

    private void OutputLoop()
    {
        double previousTime = clock.Elapsed.TotalSeconds;
        double nextTick = previousTime;

        while (!cancellation.IsCancellationRequested)
        {
            bool diagnosticActive;
            lock (sync)
                diagnosticActive = rightDiagnosticRemaining > 0 || diagnosticPending >= 1;
            if (!diagnosticActive)
            {
                diagnosticWake.WaitOne();
                previousTime = clock.Elapsed.TotalSeconds;
                nextTick = previousTime;
                continue;
            }

            double now = clock.Elapsed.TotalSeconds;
            double deltaTime = Math.Clamp(now - previousTime, 0, MaxCatchUpSeconds);
            previousTime = now;
            int output = 0;
            IntPtr destination = IntPtr.Zero;

            lock (sync)
            {
                if (active && IsTargetForeground())
                {
                    RefillBudget(now);
                    if (rightDiagnosticRemaining > 0)
                    {
                        double testTime = Math.Min(deltaTime, rightDiagnosticRemaining);
                        diagnosticPending += RightDiagnosticSpeed * testTime;
                        rightDiagnosticRemaining -= testTime;
                    }

                    destination = targetWindow;
                    if (diagnosticPending > 0)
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

                    if (diagnosticPending >= 1 && speedBudget >= 1)
                    {
                        double freshBudget = outputSpeed * deltaTime;
                        double maxStep = Math.Min(speedBudget, Math.Max(1, freshBudget));
                        output = (int)Math.Min(diagnosticPending, maxStep);
                        diagnosticPending -= output;
                        speedBudget -= output;
                    }
                }
                else
                {
                    speedBudget = 0;
                    outputSpeed = 0;
                    previousGain = null;
                    lastBudgetTime = now;
                }
            }

            if (output != 0 && !EmitMovement(output, 0, destination))
            {
                lock (sync)
                {
                    if (active && targetWindow == destination)
                    {
                        diagnosticPending += output;
                        speedBudget += output;
                    }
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
        diagnosticPending = 0;
        speedBudget = 0;
        outputSpeed = 0;
        previousGain = null;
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
        diagnosticWake.Set();
        rawInputListener.Dispose();
        outputThread.Join(500);
        diagnosticWake.Dispose();
        NativeMethods.EndHighResolutionTimer();
        cancellation.Dispose();
    }
}
