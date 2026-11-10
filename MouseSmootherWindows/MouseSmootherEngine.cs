using System.Diagnostics;
using System.Runtime.InteropServices;

namespace MouseSmootherWindows;

internal sealed class MouseSmootherEngine : IDisposable
{
    private const ulong SyntheticTag = 0x534D4F4F;
    private readonly object sync = new();
    private readonly NativeMethods.HookProc hookCallback;
    private readonly CancellationTokenSource cancellation = new();
    private readonly Thread outputThread;
    private IntPtr hook;
    private double pendingX;
    private double pendingY;
    private NativeMethods.Point previousPoint;
    private bool hasPrevious;
    private volatile bool active;
    private double maxSpeed = 500;

    public bool IsActive => active;
    public double MaxSpeed
    {
        get => maxSpeed;
        set => maxSpeed = Math.Clamp(value, 50, 5000);
    }

    public MouseSmootherEngine()
    {
        hookCallback = HookCallback;
        hook = NativeMethods.SetWindowsHookEx(
            NativeMethods.WhMouseLl, hookCallback, NativeMethods.GetModuleHandle(null), 0);
        if (hook == IntPtr.Zero) throw new InvalidOperationException("Windows 마우스 훅을 설치하지 못했습니다.");

        outputThread = new Thread(OutputLoop) { IsBackground = true, Name = "Mouse smoother output" };
        outputThread.Start();
    }

    public void Start()
    {
        lock (sync)
        {
            pendingX = 0;
            pendingY = 0;
            hasPrevious = false;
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
            hasPrevious = false;
        }
    }

    private IntPtr HookCallback(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code < 0 || wParam.ToInt32() != NativeMethods.WmMouseMove)
            return NativeMethods.CallNextHookEx(hook, code, wParam, lParam);

        var data = Marshal.PtrToStructure<NativeMethods.MouseHookData>(lParam);
        bool synthetic = data.ExtraInfo.ToUInt64() == SyntheticTag || (data.Flags & NativeMethods.LlMhfInjected) != 0;
        lock (sync)
        {
            if (synthetic)
            {
                previousPoint = data.Point;
                hasPrevious = true;
                return NativeMethods.CallNextHookEx(hook, code, wParam, lParam);
            }

            if (!active)
            {
                previousPoint = data.Point;
                hasPrevious = true;
                return NativeMethods.CallNextHookEx(hook, code, wParam, lParam);
            }

            if (hasPrevious)
            {
                pendingX += data.Point.X - previousPoint.X;
                pendingY += data.Point.Y - previousPoint.Y;
            }
            previousPoint = data.Point;
            hasPrevious = true;
        }

        // 활성 상태에서는 원래 이동을 막고 출력 스레드의 제한된 이동만 전달한다.
        return new IntPtr(1);
    }

    private void OutputLoop()
    {
        const double intervalSeconds = 1.0 / 120.0;
        var clock = Stopwatch.StartNew();
        double previousTime = clock.Elapsed.TotalSeconds;

        while (!cancellation.IsCancellationRequested)
        {
            double now = clock.Elapsed.TotalSeconds;
            double deltaTime = Math.Min(0.05, now - previousTime);
            previousTime = now;
            int outputX = 0;
            int outputY = 0;

            lock (sync)
            {
                if (active)
                {
                    double distance = Math.Sqrt(pendingX * pendingX + pendingY * pendingY);
                    double maxStep = MaxSpeed * deltaTime;
                    if (distance > 0.01 && maxStep > 0)
                    {
                        double ratio = Math.Min(distance, maxStep) / distance;
                        outputX = (int)Math.Truncate(pendingX * ratio);
                        outputY = (int)Math.Truncate(pendingY * ratio);
                        pendingX -= outputX;
                        pendingY -= outputY;
                    }
                }
            }

            if (outputX != 0 || outputY != 0) EmitMovement(outputX, outputY);
            Thread.Sleep(TimeSpan.FromSeconds(intervalSeconds));
        }
    }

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
        outputThread.Join(500);
        cancellation.Dispose();
    }
}
