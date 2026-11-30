using System.Diagnostics;
using System.Runtime.InteropServices;
using MotionSickness.Common;

namespace WindowRecorder;

internal sealed class InputEventMonitor(IntPtr targetWindow, bool externalRawInput) : IDisposable
{
    private const int WhMouseLl = 14;
    private const int WmMouseMove = 0x0200;
    private const int WmLButtonDown = 0x0201;
    private const int WmRButtonDown = 0x0204;
    private const uint MouseInjected = 0x00000001;
    internal const double MouseSampleSeconds = 0.04;

    private readonly Stopwatch clock = new();
    private readonly List<double> events = new();
    private readonly List<(double Time, double Speed)> mouseSpeeds = new();
    private HookProc? mouseProc;
    private RawMouseInputListener? rawInputListener;
    private IntPtr mouseHook;
    private bool usesRawInput;
    private double lastMouseEvent = -1;
    private Point? lastMousePoint;
    private long bucketIndex = -1;
    private double bucketTime;
    private double bucketDistance;

    public void Start()
    {
        mouseProc = MouseCallback;
        IntPtr module = GetModuleHandle(null);
        mouseHook = SetWindowsHookEx(WhMouseLl, mouseProc, module, 0);
        if (mouseHook == IntPtr.Zero)
        {
            Dispose();
            throw new InvalidOperationException("입력 시각 측정을 시작하지 못했습니다.");
        }
        if (!externalRawInput)
        {
            try { rawInputListener = new RawMouseInputListener(RecordRelativeMouseMove); }
            catch (InvalidOperationException) { }
        }
        usesRawInput = externalRawInput || rawInputListener is not null;
        Resume();
    }

    public void Pause()
    {
        clock.Stop();
        lastMousePoint = null;
        FlushMouseBucket();
        bucketIndex = -1;
    }

    public void Resume() => clock.Start();

    public IReadOnlyList<double> Stop()
    {
        Pause();
        RemoveHooks();
        return events.ToArray();
    }

    public IReadOnlyList<(double Time, double Speed)> GetMouseSpeeds() =>
        mouseSpeeds.ToArray();

    public string MouseSpeedUnit => usesRawInput ? "counts/s" : "px/s";

    public void RecordRelativeMouseMove(int dx, int dy)
    {
        if (clock.IsRunning && usesRawInput && IsTargetForeground())
            RecordMovement(dx, dy, clock.Elapsed.TotalSeconds);
    }

    private IntPtr MouseCallback(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code >= 0 && clock.IsRunning && IsTargetForeground())
        {
            int message = wParam.ToInt32();
            if (message is WmLButtonDown or WmRButtonDown)
            {
                AddEvent(clock.Elapsed.TotalSeconds);
            }
            else if (!usesRawInput && message == WmMouseMove)
            {
                var data = Marshal.PtrToStructure<MouseHookData>(lParam);
                if ((data.Flags & MouseInjected) == 0)
                {
                    if (lastMousePoint is Point last)
                        RecordMovement(data.Point.X - last.X, data.Point.Y - last.Y, clock.Elapsed.TotalSeconds);
                    lastMousePoint = data.Point;
                }
            }
        }
        else
        {
            lastMousePoint = null;
        }
        return CallNextHookEx(mouseHook, code, wParam, lParam);
    }

    private void RecordMovement(int dx, int dy, double time)
    {
        if (dx == 0 && dy == 0) return;
        long index = (long)(time / MouseSampleSeconds);
        if (index != bucketIndex)
        {
            FlushMouseBucket();
            bucketIndex = index;
        }
        bucketTime = time;
        bucketDistance += Math.Sqrt((double)dx * dx + (double)dy * dy);
        if (bucketDistance >= 5 && time - lastMouseEvent >= 0.12)
        {
            AddEvent(time);
            lastMouseEvent = time;
        }
    }

    private void FlushMouseBucket()
    {
        if (bucketDistance > 0)
            mouseSpeeds.Add((bucketTime, bucketDistance / MouseSampleSeconds));
        bucketTime = 0;
        bucketDistance = 0;
    }

    private void AddEvent(double time)
    {
        if (events.Count == 0 || time - events[^1] >= 0.08) events.Add(time);
    }

    private bool IsTargetForeground() => GetForegroundWindow() == targetWindow;

    private void RemoveHooks()
    {
        rawInputListener?.Dispose();
        rawInputListener = null;
        if (mouseHook != IntPtr.Zero) UnhookWindowsHookEx(mouseHook);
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

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string? moduleName);
}
