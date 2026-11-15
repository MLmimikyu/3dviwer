using System.Runtime.InteropServices;

namespace MouseSmootherWindows;

internal sealed class RawMouseInputListener : NativeWindow, IDisposable
{
    private const int HwndMessage = -3;
    private readonly Action<int, int> onRelativeMove;
    private bool registered;

    public RawMouseInputListener(Action<int, int> onRelativeMove)
    {
        this.onRelativeMove = onRelativeMove;
        CreateHandle(new CreateParams
        {
            Caption = "MouseSmoother.RawInput",
            Parent = new IntPtr(HwndMessage)
        });

        var device = new NativeMethods.RawInputDevice
        {
            UsagePage = NativeMethods.HidUsagePageGeneric,
            Usage = NativeMethods.HidUsageMouse,
            Flags = NativeMethods.RawInputSink,
            Target = Handle
        };

        registered = NativeMethods.RegisterRawInputDevices(
            [device], 1, (uint)Marshal.SizeOf<NativeMethods.RawInputDevice>());
        if (!registered)
        {
            DestroyHandle();
            throw new InvalidOperationException("마우스 상대 입력을 등록하지 못했습니다.");
        }
    }

    protected override void WndProc(ref Message message)
    {
        if (message.Msg == NativeMethods.WmInput)
        {
            try { ReadMouseMovement(message.LParam); }
            finally { base.WndProc(ref message); }
            return;
        }

        base.WndProc(ref message);
    }

    private void ReadMouseMovement(IntPtr rawInputHandle)
    {
        uint headerSize = (uint)Marshal.SizeOf<NativeMethods.RawInputHeader>();
        uint size = 0;
        uint result = NativeMethods.GetRawInputData(
            rawInputHandle, NativeMethods.RawInput, IntPtr.Zero, ref size, headerSize);
        if (result != 0 || size < Marshal.SizeOf<NativeMethods.RawInputData>()) return;

        IntPtr buffer = Marshal.AllocHGlobal((int)size);
        try
        {
            result = NativeMethods.GetRawInputData(
                rawInputHandle, NativeMethods.RawInput, buffer, ref size, headerSize);
            if (result == uint.MaxValue) return;

            var input = Marshal.PtrToStructure<NativeMethods.RawInputData>(buffer);
            if (input.Header.Type != NativeMethods.RawInputTypeMouse ||
                input.Header.Device == IntPtr.Zero ||
                (input.Mouse.Flags & NativeMethods.MouseMoveAbsolute) != 0 ||
                input.Mouse.ExtraInformation == 0x534D4F4F)
            {
                return;
            }

            if (input.Mouse.LastX != 0 || input.Mouse.LastY != 0)
                onRelativeMove(input.Mouse.LastX, input.Mouse.LastY);
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    public void Dispose()
    {
        if (registered)
        {
            var remove = new NativeMethods.RawInputDevice
            {
                UsagePage = NativeMethods.HidUsagePageGeneric,
                Usage = NativeMethods.HidUsageMouse,
                Flags = NativeMethods.RawInputRemove,
                Target = IntPtr.Zero
            };
            NativeMethods.RegisterRawInputDevices(
                [remove], 1, (uint)Marshal.SizeOf<NativeMethods.RawInputDevice>());
            registered = false;
        }

        if (Handle != IntPtr.Zero) DestroyHandle();
    }
}
