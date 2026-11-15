using System.Diagnostics;
using System.Runtime.InteropServices;

namespace WindowRecorder;

internal sealed class InputEventMonitor : IDisposable
{
    private const int WhKeyboardLl = 13;
    private const int WhMouseLl = 14;
    private const int WmKeyDown = 0x0100;
    private const int WmSysKeyDown = 0x0104;
    private const int WmMouseMove = 0x0200;
    private const int WmLButtonDown = 0x0201;
    private const int WmRButtonDown = 0x0204;

    private readonly Stopwatch clock = new();
    private readonly List<double> events = new();
    private readonly List<(double Time, double Speed)> mouseSpeeds = new();
    private readonly object sync = new();
    private readonly HookProc keyboardProc;
    private readonly HookProc mouseProc;
    private IntPtr keyboardHook;
    private IntPtr mouseHook;
    private double lastMouseEvent = -1;
    private double lastMousePointTime = -1;
    private Point lastMousePoint;

    public InputEventMonitor()
    {
        keyboardProc = KeyboardCallback;
        mouseProc = MouseCallback;
    }

    public void Start()
    {
        clock.Restart();
        IntPtr module = GetModuleHandle(null);
        keyboardHook = SetWindowsHookEx(WhKeyboardLl, keyboardProc, module, 0);
        mouseHook = SetWindowsHookEx(WhMouseLl, mouseProc, module, 0);
        if (keyboardHook == IntPtr.Zero || mouseHook == IntPtr.Zero)
        {
            Dispose();
            throw new InvalidOperationException("입력 시각 측정을 시작하지 못했습니다.");
        }
    }

    public IReadOnlyList<double> Stop()
    {
        clock.Stop();
        RemoveHooks();
        lock (sync) return events.ToArray();
    }

    public IReadOnlyList<(double Time, double Speed)> GetMouseSpeeds()
    {
        lock (sync) return mouseSpeeds.ToArray();
    }

    private IntPtr KeyboardCallback(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code >= 0 && (wParam.ToInt32() == WmKeyDown || wParam.ToInt32() == WmSysKeyDown))
        {
            int key = Marshal.ReadInt32(lParam);
            if (IsMovementKey(key)) AddEvent();
        }
        return CallNextHookEx(keyboardHook, code, wParam, lParam);
    }

    private IntPtr MouseCallback(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code >= 0)
        {
            int message = wParam.ToInt32();
            if (message is WmLButtonDown or WmRButtonDown)
            {
                AddEvent();
            }
            else if (message == WmMouseMove)
            {
                var data = Marshal.PtrToStructure<MouseHookData>(lParam);
                double now = clock.Elapsed.TotalSeconds;
                int distance = Math.Abs(data.Point.X - lastMousePoint.X) + Math.Abs(data.Point.Y - lastMousePoint.Y);
                double elapsed = now - lastMousePointTime;
                if (lastMousePointTime >= 0 && elapsed > 0 && distance > 0)
                {
                    double dx = data.Point.X - lastMousePoint.X;
                    double dy = data.Point.Y - lastMousePoint.Y;
                    double speed = Math.Sqrt(dx * dx + dy * dy) / elapsed;
                    lock (sync) mouseSpeeds.Add((now, speed));
                }
                if (distance >= 5 && now - lastMouseEvent >= 0.12)
                {
                    AddEvent();
                    lastMouseEvent = now;
                }
                lastMousePoint = data.Point;
                lastMousePointTime = now;
            }
        }
        return CallNextHookEx(mouseHook, code, wParam, lParam);
    }

    private void AddEvent()
    {
        double time = clock.Elapsed.TotalSeconds;
        lock (sync)
        {
            if (events.Count == 0 || time - events[^1] >= 0.08) events.Add(time);
        }
    }

    private static bool IsMovementKey(int key) => key is
        0x57 or 0x41 or 0x53 or 0x44 or // W A S D
        0x20 or                         // Space
        0x25 or 0x26 or 0x27 or 0x28;  // Arrow keys

    private void RemoveHooks()
    {
        if (keyboardHook != IntPtr.Zero) UnhookWindowsHookEx(keyboardHook);
        if (mouseHook != IntPtr.Zero) UnhookWindowsHookEx(mouseHook);
        keyboardHook = IntPtr.Zero;
        mouseHook = IntPtr.Zero;
    }

    public void Dispose()
    {
        clock.Stop();
        RemoveHooks();
    }

    private delegate IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct MouseHookData
    {
        public Point Point;
        public uint MouseData;
        public uint Flags;
        public uint Time;
        public IntPtr ExtraInfo;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, HookProc callback, IntPtr module, uint threadId);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hook);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string? moduleName);
}
