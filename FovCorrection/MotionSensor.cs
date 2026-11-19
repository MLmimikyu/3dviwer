using System.Diagnostics;
using System.Runtime.InteropServices;

namespace FovCorrection;

/// <summary>
/// Measures how fast the view is turning (mouse) and whether the player is moving (keys).
/// Uses a low-level mouse hook rather than Raw Input, because a process may register only one
/// Raw Input window per device class and the mouse smoother in this app already owns it.
/// </summary>
internal sealed class MotionSensor : IDisposable
{
    // W, A, S, D and the arrow keys.
    private static readonly int[] MovementKeys = [0x57, 0x41, 0x53, 0x44, 0x25, 0x26, 0x27, 0x28];

    private readonly NativeMethods.HookProc callback;
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private IntPtr hook;
    private NativeMethods.NativePoint previous;
    private bool hasPrevious;
    private double pendingDx;
    private double pendingDy;
    private double lastSampleTime;

    /// <summary>Smoothed mouse speed in pixels per second.</summary>
    public double MouseSpeed { get; private set; }

    public MotionSensor()
    {
        callback = HookCallback;
        hook = NativeMethods.SetWindowsHookEx(NativeMethods.WhMouseLl, callback, NativeMethods.GetModuleHandle(null), 0);
        if (hook == IntPtr.Zero) throw new InvalidOperationException("마우스 움직임 감지를 시작하지 못했습니다.");
    }

    private IntPtr HookCallback(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code >= 0 && wParam.ToInt32() == NativeMethods.WmMouseMove)
        {
            var data = Marshal.PtrToStructure<NativeMethods.MouseHookData>(lParam);
            // Games that re-center the cursor every frame make consecutive hook points meaningless, so
            // prefer the offset from the current cursor position. When the cursor has already moved
            // (that offset is zero), fall back to the offset from the previous hook point.
            int dx = 0, dy = 0;
            if (NativeMethods.GetCursorPos(out var current))
            {
                dx = data.Point.X - current.X;
                dy = data.Point.Y - current.Y;
            }
            if (dx == 0 && dy == 0 && hasPrevious)
            {
                dx = data.Point.X - previous.X;
                dy = data.Point.Y - previous.Y;
            }
            previous = data.Point;
            hasPrevious = true;
            pendingDx += dx;
            pendingDy += dy;
        }
        return NativeMethods.CallNextHookEx(hook, code, wParam, lParam);
    }

    /// <summary>Folds the movement collected since the last call into <see cref="MouseSpeed"/>.</summary>
    public void Sample()
    {
        double now = clock.Elapsed.TotalSeconds;
        double elapsed = Math.Max(0.001, now - lastSampleTime);
        lastSampleTime = now;
        // Signed sums keep the net motion, so the smoother's cancel-and-replay input is not double counted.
        double instant = Math.Sqrt(pendingDx * pendingDx + pendingDy * pendingDy) / elapsed;
        pendingDx = 0;
        pendingDy = 0;
        double response = 1 - Math.Exp(-elapsed / 0.08);
        MouseSpeed += (Math.Min(20000, instant) - MouseSpeed) * response;
    }

    public static bool IsMovementKeyDown() => MovementKeys.Any(key => (NativeMethods.GetAsyncKeyState(key) & 0x8000) != 0);

    public void Dispose()
    {
        if (hook != IntPtr.Zero) NativeMethods.UnhookWindowsHookEx(hook);
        hook = IntPtr.Zero;
    }
}
