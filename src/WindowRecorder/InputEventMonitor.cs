using System.Diagnostics;
using System.Runtime.InteropServices;
using MotionSickness.Common;

namespace WindowRecorder;

internal sealed class InputEventMonitor(IntPtr targetWindow, bool externalRawInput) : IDisposable
{
    private const int WhKeyboardLl = 13;
    private const int WhMouseLl = 14;
    private const int WmKeyDown = 0x0100;
    private const int WmKeyUp = 0x0101;
    private const int WmSysKeyDown = 0x0104;
    private const int WmSysKeyUp = 0x0105;
    private const int WmMouseMove = 0x0200;
    private const int WmLButtonDown = 0x0201;
    private const int WmRButtonDown = 0x0204;
    private const int WmMouseWheel = 0x020A;
    private const int WmMouseHorizontalWheel = 0x020E;
    private const uint MouseInjected = 0x00000001;
    internal const double MouseSampleSeconds = 0.04;

    private readonly Stopwatch clock = new();
    private static readonly int[] MovementKeys = [0x57, 0x41, 0x53, 0x44, 0x20, 0x25, 0x26, 0x27, 0x28];
    private readonly List<double> events = new();
    private readonly List<(double Time, double Speed)> mouseSpeeds = new();
    private readonly List<FovLookSample> lookSamples = new();
    private readonly List<double> lookExclusions = new();
    private HookProc? keyboardProc;
    private HookProc? mouseProc;
    private RawMouseInputListener? rawInputListener;
    private IntPtr keyboardHook;
    private IntPtr mouseHook;
    private bool usesRawInput;
    private double lastMouseEvent = -1;
    private Point? lastMousePoint;
    private long bucketIndex = -1;
    private double bucketTime;
    private double bucketDistance;
    private double bucketStart;
    private double bucketHorizontal;
    private double bucketVertical;
    private double bucketHorizontalDelta;
    private bool bucketMovementHeld;
    private int lookSection;

    public void Start()
    {
        keyboardProc = KeyboardCallback;
        mouseProc = MouseCallback;
        IntPtr module = GetModuleHandle(null);
        keyboardHook = SetWindowsHookEx(WhKeyboardLl, keyboardProc, module, 0);
        mouseHook = SetWindowsHookEx(WhMouseLl, mouseProc, module, 0);
        if (keyboardHook == IntPtr.Zero || mouseHook == IntPtr.Zero)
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
        lookSection++;
    }

    public void Resume() => clock.Start();

    public IReadOnlyList<double> Stop()
    {
        Pause();
        FlushMouseBucket();
        RemoveHooks();
        return events.ToArray();
    }

    public IReadOnlyList<(double Time, double Speed)> GetMouseSpeeds() =>
        mouseSpeeds.ToArray();

    public FovLookRecording? GetFovLookRecording() => usesRawInput
        ? new FovLookRecording(lookSamples.ToArray(), lookExclusions.ToArray())
        : null;

    public string MouseSpeedUnit => usesRawInput ? "counts/s" : "px/s";

    public void RecordRelativeMouseMove(int dx, int dy)
    {
        if (clock.IsRunning && usesRawInput && IsTargetForeground())
            RecordMovement(dx, dy, clock.Elapsed.TotalSeconds);
    }

    private IntPtr KeyboardCallback(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code >= 0 && clock.IsRunning && (wParam.ToInt32() is WmKeyDown or WmSysKeyDown or WmKeyUp or WmSysKeyUp) &&
            IsTargetForeground())
        {
            int key = Marshal.ReadInt32(lParam);
            if (Array.IndexOf(MovementKeys, key) >= 0)
            {
                double time = clock.Elapsed.TotalSeconds;
                if (usesRawInput) lookExclusions.Add(time);
                if (wParam.ToInt32() is WmKeyDown or WmSysKeyDown) AddEvent(time);
            }
        }
        return CallNextHookEx(keyboardHook, code, wParam, lParam);
    }

    private IntPtr MouseCallback(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code >= 0 && clock.IsRunning && IsTargetForeground())
        {
            int message = wParam.ToInt32();
            if (message is WmLButtonDown or WmRButtonDown)
            {
                double time = clock.Elapsed.TotalSeconds;
                if (usesRawInput) lookExclusions.Add(time);
                AddEvent(time);
            }
            else if (usesRawInput && message is WmMouseWheel or WmMouseHorizontalWheel)
            {
                lookExclusions.Add(clock.Elapsed.TotalSeconds);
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
            bucketStart = time;
            bucketMovementHeld = usesRawInput && MovementKeys.Any(key => (GetAsyncKeyState(key) & 0x8000) != 0);
        }
        double horizontal = Math.Abs((double)dx);
        double vertical = Math.Abs((double)dy);
        bucketTime = time;
        bucketDistance += Math.Sqrt(horizontal * horizontal + vertical * vertical);
        if (usesRawInput)
        {
            bucketHorizontal += horizontal;
            bucketVertical += vertical;
            bucketHorizontalDelta += dx;
        }
        if (bucketDistance >= 5 && time - lastMouseEvent >= 0.12)
        {
            AddEvent(time);
            lastMouseEvent = time;
        }
    }

    private void FlushMouseBucket()
    {
        if (bucketDistance > 0)
        {
            mouseSpeeds.Add((bucketTime, bucketDistance / MouseSampleSeconds));
            if (usesRawInput)
                lookSamples.Add(new FovLookSample(bucketStart, bucketTime, bucketHorizontal,
                    bucketVertical, bucketHorizontalDelta, bucketMovementHeld, lookSection));
        }
        bucketTime = 0;
        bucketDistance = 0;
        bucketHorizontal = 0;
        bucketVertical = 0;
        bucketHorizontalDelta = 0;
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

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int key);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string? moduleName);
}
