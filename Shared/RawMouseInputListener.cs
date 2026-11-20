using System.Runtime.InteropServices;

namespace MotionSickness.Common;

internal sealed class RawMouseInputListener : NativeWindow, IDisposable
{
    private const int HwndMessage = -3;
    private const int WmInput = 0x00FF;
    private const uint RawInput = 0x10000003;
    private const uint RawInputTypeMouse = 0;
    private const uint RawInputSink = 0x00000100;
    private const uint RawInputRemove = 0x00000001;
    private const ushort HidUsagePageGeneric = 0x01;
    private const ushort HidUsageMouse = 0x02;
    private const ushort MouseMoveAbsolute = 0x0001;
    internal const uint SyntheticMouseTag = 0x534D4F4F;
    private readonly Action<int, int> onRelativeMove;
    private bool registered;

    public RawMouseInputListener(Action<int, int> onRelativeMove)
    {
        this.onRelativeMove = onRelativeMove;
        CreateHandle(new CreateParams
        {
            Caption = "MotionSickness.RawInput",
            Parent = new IntPtr(HwndMessage)
        });

        var device = new RawInputDevice
        {
            UsagePage = HidUsagePageGeneric,
            Usage = HidUsageMouse,
            Flags = RawInputSink,
            Target = Handle
        };

        registered = RegisterRawInputDevices([device], 1, (uint)Marshal.SizeOf<RawInputDevice>());
        if (!registered)
        {
            DestroyHandle();
            throw new InvalidOperationException("마우스 상대 입력을 등록하지 못했습니다.");
        }
    }

    protected override void WndProc(ref Message message)
    {
        if (message.Msg == WmInput)
        {
            try { ReadMouseMovement(message.LParam); }
            finally { base.WndProc(ref message); }
            return;
        }

        base.WndProc(ref message);
    }

    private void ReadMouseMovement(IntPtr rawInputHandle)
    {
        uint headerSize = (uint)Marshal.SizeOf<RawInputHeader>();
        uint size = (uint)Marshal.SizeOf<RawInputData>();
        uint expectedSize = size;
        uint result = GetRawInputData(rawInputHandle, RawInput, out RawInputData input, ref size, headerSize);
        if (result != expectedSize || input.Header.Type != RawInputTypeMouse || input.Header.Device == IntPtr.Zero ||
            (input.Mouse.Flags & MouseMoveAbsolute) != 0 || input.Mouse.ExtraInformation == SyntheticMouseTag)
        {
            return;
        }
        if (input.Mouse.LastX != 0 || input.Mouse.LastY != 0)
            onRelativeMove(input.Mouse.LastX, input.Mouse.LastY);
    }

    public void Dispose()
    {
        if (registered)
        {
            var remove = new RawInputDevice
            {
                UsagePage = HidUsagePageGeneric,
                Usage = HidUsageMouse,
                Flags = RawInputRemove,
                Target = IntPtr.Zero
            };
            RegisterRawInputDevices([remove], 1, (uint)Marshal.SizeOf<RawInputDevice>());
            registered = false;
        }

        if (Handle != IntPtr.Zero) DestroyHandle();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RawInputDevice
    {
        public ushort UsagePage;
        public ushort Usage;
        public uint Flags;
        public IntPtr Target;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RawInputHeader
    {
        public uint Type;
        public uint Size;
        public IntPtr Device;
        public IntPtr WParam;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct RawMouse
    {
        [FieldOffset(0)] public ushort Flags;
        [FieldOffset(12)] public int LastX;
        [FieldOffset(16)] public int LastY;
        [FieldOffset(20)] public uint ExtraInformation;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RawInputData
    {
        public RawInputHeader Header;
        public RawMouse Mouse;
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RegisterRawInputDevices([In] RawInputDevice[] devices, uint count, uint size);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint GetRawInputData(IntPtr rawInput, uint command, out RawInputData data, ref uint size, uint headerSize);
}
