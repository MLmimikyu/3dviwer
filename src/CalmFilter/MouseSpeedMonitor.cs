using System.Diagnostics;
using System.Runtime.InteropServices;

namespace CalmFilter;

internal sealed class MouseSpeedMonitor : IDisposable
{
    private readonly NativeMethods.HookProc callback;
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private IntPtr hook;
    private NativeMethods.NativePoint previous;
    private double previousTime;
    private bool hasPrevious;

    public double Speed { get; private set; }

    public MouseSpeedMonitor()
    {
        callback = HookCallback;
        hook = NativeMethods.SetWindowsHookEx(
            NativeMethods.WhMouseLl, callback, NativeMethods.GetModuleHandle(null), 0);
        if (hook == IntPtr.Zero) throw new InvalidOperationException("마우스 속도 감지를 시작하지 못했습니다.");
    }

    private IntPtr HookCallback(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code >= 0 && wParam.ToInt32() == NativeMethods.WmMouseMove)
        {
            var data = Marshal.PtrToStructure<NativeMethods.MouseHookData>(lParam);
            double now = clock.Elapsed.TotalSeconds;
            if (hasPrevious)
            {
                double elapsed = now - previousTime;
                if (elapsed > 0.001)
                {
                    double dx = data.Point.X - previous.X;
                    double dy = data.Point.Y - previous.Y;
                    double instant = Math.Sqrt(dx * dx + dy * dy) / elapsed;
                    Speed = Speed * 0.68 + Math.Min(6000, instant) * 0.32;
                }
            }
            previous = data.Point;
            previousTime = now;
            hasPrevious = true;
        }
        return NativeMethods.CallNextHookEx(hook, code, wParam, lParam);
    }

    public void Decay() => Speed *= 0.82;

    public void Dispose()
    {
        if (hook != IntPtr.Zero) NativeMethods.UnhookWindowsHookEx(hook);
        hook = IntPtr.Zero;
    }
}
