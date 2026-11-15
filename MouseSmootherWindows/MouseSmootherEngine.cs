using System.Runtime.InteropServices;
using System.Diagnostics;

namespace MouseSmootherWindows;

internal sealed class MouseSmootherEngine : IDisposable
{
    private const ulong SyntheticTag = 0x534D4F4F;
    private const double MaxCatchUpSeconds = 0.05;
    private readonly object sync = new();
    private readonly NativeMethods.HookProc hookCallback;
    private readonly CancellationTokenSource cancellation = new();
    private readonly Thread outputThread;
    private readonly RawMouseInputListener rawInputListener;
    private IntPtr hook;
    private double pendingX;
    private double pendingY;
    private double outputBudget;
    private double rightDiagnosticRemaining;
    private IntPtr targetWindow;
    private volatile bool active;
    private double maxSpeed = 500;

    public bool IsActive => active;
    public IntPtr TargetWindow
    {
        get { lock (sync) return targetWindow; }
        set
        {
            lock (sync)
            {
                targetWindow = value;
                pendingX = 0;
                pendingY = 0;
                outputBudget = 0;
                rightDiagnosticRemaining = 0;
            }
        }
    }
    public double MaxSpeed
    {
        get
        {
            lock (sync) return maxSpeed;
        }
        set
        {
            lock (sync)
            {
                maxSpeed = Math.Clamp(value, 50, 20000);
                outputBudget = 0;
            }
        }
    }

    public MouseSmootherEngine()
    {
        hookCallback = HookCallback;
        rawInputListener = new RawMouseInputListener(OnRelativeMouseMove);
        hook = NativeMethods.SetWindowsHookEx(
            NativeMethods.WhMouseLl, hookCallback, NativeMethods.GetModuleHandle(null), 0);
        if (hook == IntPtr.Zero)
        {
            rawInputListener.Dispose();
            throw new InvalidOperationException("Windows 마우스 훅을 설치하지 못했습니다.");
        }

        outputThread = new Thread(OutputLoop) { IsBackground = true, Name = "Mouse smoother output" };
        outputThread.Start();
    }

    public void Start()
    {
        lock (sync)
        {
            if (targetWindow == IntPtr.Zero || !NativeMethods.IsWindow(targetWindow))
                throw new InvalidOperationException("먼저 보정할 게임 창을 선택하세요.");
            pendingX = 0;
            pendingY = 0;
            outputBudget = 0;
            rightDiagnosticRemaining = 0;
            active = true;
        }
    }

    public void Stop()
    {
        lock (sync)
        {
            active = false;
            pendingX = 0;
            pendingY = 0;
            outputBudget = 0;
            rightDiagnosticRemaining = 0;
        }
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
        lock (sync)
        {
            if (!active || !IsTargetForeground())
            {
                pendingX = 0;
                pendingY = 0;
                outputBudget = 0;
                return;
            }
            pendingX += dx;
            pendingY += dy;
        }
    }

    private IntPtr HookCallback(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code < 0 || wParam.ToInt32() != NativeMethods.WmMouseMove)
            return NativeMethods.CallNextHookEx(hook, code, wParam, lParam);

        var data = Marshal.PtrToStructure<NativeMethods.MouseHookData>(lParam);
        bool synthetic = data.ExtraInfo.ToUInt64() == SyntheticTag || (data.Flags & NativeMethods.LlMhfInjected) != 0;
        if (synthetic) return NativeMethods.CallNextHookEx(hook, code, wParam, lParam);

        bool shouldSuppress;
        lock (sync)
        {
            shouldSuppress = active && IsTargetForeground();
        }

        // Relative movement is queued from WM_INPUT; this hook suppresses its
        // legacy cursor event so it is not also applied at full speed.
        return shouldSuppress ? new IntPtr(1) : NativeMethods.CallNextHookEx(hook, code, wParam, lParam);
    }

    private void OutputLoop()
    {
        const double intervalSeconds = 1.0 / 120.0;
        var clock = Stopwatch.StartNew();
        double previousTime = clock.Elapsed.TotalSeconds;

        while (!cancellation.IsCancellationRequested)
        {
            double now = clock.Elapsed.TotalSeconds;
            // Thread.Sleep can overshoot its requested interval on Windows.
            // Base the output allowance on measured time, not an assumed 120 Hz.
            double deltaTime = Math.Clamp(now - previousTime, 0, MaxCatchUpSeconds);
            previousTime = now;
            int outputX = 0;
            int outputY = 0;

            lock (sync)
            {
                if (active && IsTargetForeground())
                {
                    if (rightDiagnosticRemaining > 0)
                    {
                        double testTime = Math.Min(deltaTime, rightDiagnosticRemaining);
                        pendingX += maxSpeed * testTime;
                        rightDiagnosticRemaining -= testTime;
                    }

                    double distance = Math.Sqrt(pendingX * pendingX + pendingY * pendingY);
                    if (distance >= 1)
                    {
                        // Mouse output uses integer counts. Accumulate fractional
                        // counts so low speed settings still emit occasional pixels.
                        outputBudget += maxSpeed * deltaTime;
                        double maxStep = Math.Min(outputBudget, Math.Max(1, maxSpeed * deltaTime));
                        if (outputBudget >= 1)
                        {
                            double targetDistance = Math.Min(distance, maxStep);
                            double ratio = targetDistance / distance;
                            outputX = (int)Math.Round(pendingX * ratio, MidpointRounding.AwayFromZero);
                            outputY = (int)Math.Round(pendingY * ratio, MidpointRounding.AwayFromZero);

                            double outputDistance = Math.Sqrt(outputX * outputX + outputY * outputY);
                            if (outputDistance > targetDistance || outputDistance > distance)
                            {
                                outputX = (int)Math.Truncate(pendingX * ratio);
                                outputY = (int)Math.Truncate(pendingY * ratio);
                                outputDistance = Math.Sqrt(outputX * outputX + outputY * outputY);
                            }

                            // Rounding both axes can still yield zero for a
                            // diagonal one-pixel step. Use the dominant axis then.
                            if (outputX == 0 && outputY == 0 && maxStep >= 1)
                            {
                                if (Math.Abs(pendingX) >= Math.Abs(pendingY)) outputX = Math.Sign(pendingX);
                                else outputY = Math.Sign(pendingY);
                                outputDistance = 1;
                            }

                            if (outputDistance > 0)
                            {
                                pendingX -= outputX;
                                pendingY -= outputY;
                                outputBudget = Math.Max(0, outputBudget - outputDistance);
                            }
                        }
                    }
                    else outputBudget = 0;
                }
                else
                {
                    pendingX = 0;
                    pendingY = 0;
                    outputBudget = 0;
                }
            }

            if (outputX != 0 || outputY != 0) EmitMovement(outputX, outputY);
            Thread.Sleep(TimeSpan.FromSeconds(intervalSeconds));
        }
    }

    private bool IsTargetForeground() =>
        targetWindow != IntPtr.Zero && NativeMethods.IsWindow(targetWindow) &&
        NativeMethods.GetForegroundWindow() == targetWindow;

    private static void EmitMovement(int x, int y)
    {
        var inputs = new[]
        {
            new NativeMethods.Input
            {
                Type = NativeMethods.InputMouse,
                Mouse = new NativeMethods.MouseInput
                {
                    Dx = x,
                    Dy = y,
                    Flags = NativeMethods.MouseEventMove,
                    ExtraInfo = new UIntPtr(SyntheticTag)
                }
            }
        };
        NativeMethods.SendInput(1, inputs, Marshal.SizeOf<NativeMethods.Input>());
    }

    public void Dispose()
    {
        Stop();
        cancellation.Cancel();
        if (hook != IntPtr.Zero) NativeMethods.UnhookWindowsHookEx(hook);
        hook = IntPtr.Zero;
        rawInputListener.Dispose();
        outputThread.Join(500);
        cancellation.Dispose();
    }
}
