using System.Runtime.InteropServices;
using System.Text;
using Vortice.Direct3D11;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX.Direct3D11;
using WinRT;

namespace FovCorrection;

internal static unsafe class CaptureInterop
{
    private static readonly Guid CaptureFactoryId = new("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356");
    private static readonly Guid CaptureItemId = new("79C3F95B-31F7-4EC2-A464-632EF5D30760");
    private static readonly Guid SurfaceAccessId = new("a9b3d012-3df2-4ee3-b8d1-8695f457d3c1");
    private static readonly Guid TextureId = new("6f15aaf2-d208-4e89-9ab4-489535d34f9c");

    public static GraphicsCaptureItem CreateItem(IntPtr window)
    {
        const string className = "Windows.Graphics.Capture.GraphicsCaptureItem";
        Marshal.ThrowExceptionForHR(WindowsCreateString(className, className.Length, out var name));
        try
        {
            Marshal.ThrowExceptionForHR(RoGetActivationFactory(name, CaptureFactoryId, out var factory));
            try
            {
                IntPtr item = IntPtr.Zero;
                Guid iid = CaptureItemId;
                // IGraphicsCaptureItemInterop::CreateForWindow, after the IUnknown slots.
                var create = (delegate* unmanaged[Stdcall]<IntPtr, IntPtr, Guid*, IntPtr*, int>)VTable(factory)[3];
                Marshal.ThrowExceptionForHR(create(factory, window, &iid, &item));
                try { return MarshalInspectable<GraphicsCaptureItem>.FromAbi(item); }
                finally { Marshal.Release(item); }
            }
            finally { Marshal.Release(factory); }
        }
        finally { WindowsDeleteString(name); }
    }

    public static IDirect3DDevice CreateDevice(IntPtr dxgiDevice)
    {
        Marshal.ThrowExceptionForHR(CreateDirect3D11DeviceFromDXGIDevice(dxgiDevice, out var result));
        try { return MarshalInterface<IDirect3DDevice>.FromAbi(result); }
        finally { Marshal.Release(result); }
    }

    public static ID3D11Texture2D GetTexture(IDirect3DSurface surface)
    {
        using var reference = MarshalInterface<IDirect3DSurface>.CreateMarshaler(surface);
        Guid accessId = SurfaceAccessId;
        Marshal.ThrowExceptionForHR(Marshal.QueryInterface(reference.ThisPtr, ref accessId, out var access));
        try
        {
            IntPtr texture = IntPtr.Zero;
            Guid iid = TextureId;
            // IDirect3DDxgiInterfaceAccess::GetInterface, after the IUnknown slots.
            var get = (delegate* unmanaged[Stdcall]<IntPtr, Guid*, IntPtr*, int>)VTable(access)[3];
            Marshal.ThrowExceptionForHR(get(access, &iid, &texture));
            return new ID3D11Texture2D(texture);
        }
        finally { Marshal.Release(access); }
    }

    public static Rectangle GetCaptureBounds(IntPtr target)
    {
        const int extendedFrameBounds = 9;
        if (DwmGetWindowAttribute(target, extendedFrameBounds, out var rect, 16) != 0)
            NativeMethods.GetWindowRect(target, out rect);
        return Rectangle.FromLTRB(rect.Left, rect.Top, rect.Right, rect.Bottom);
    }

    public static byte[] Compile(string source, string entry, string profile)
    {
        byte[] data = Encoding.ASCII.GetBytes(source);
        fixed (byte* input = data)
        {
            int result = D3DCompile(input, (nuint)data.Length, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero,
                entry, profile, 0, 0, out var code, out var errors);
            try
            {
                if (result < 0)
                    throw new InvalidOperationException(errors == IntPtr.Zero ? "Could not compile the FOV shader."
                        : Marshal.PtrToStringAnsi(BlobPointer(errors)));
                var bytes = new byte[checked((int)BlobSize(code))];
                Marshal.Copy(BlobPointer(code), bytes, 0, bytes.Length);
                return bytes;
            }
            finally
            {
                if (errors != IntPtr.Zero) Marshal.Release(errors);
                if (code != IntPtr.Zero) Marshal.Release(code);
            }
        }
    }

    private static IntPtr* VTable(IntPtr value) => *(IntPtr**)value;

    private static IntPtr BlobPointer(IntPtr blob) =>
        ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr>)VTable(blob)[3])(blob);

    private static nuint BlobSize(IntPtr blob) =>
        ((delegate* unmanaged[Stdcall]<IntPtr, nuint>)VTable(blob)[4])(blob);

    [DllImport("combase.dll", CharSet = CharSet.Unicode)]
    private static extern int WindowsCreateString(string source, int length, out IntPtr result);

    [DllImport("combase.dll")]
    private static extern int WindowsDeleteString(IntPtr value);

    [DllImport("combase.dll")]
    private static extern int RoGetActivationFactory(IntPtr name, in Guid iid, out IntPtr result);

    [DllImport("d3d11.dll")]
    private static extern int CreateDirect3D11DeviceFromDXGIDevice(IntPtr device, out IntPtr result);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out NativeMethods.NativeRect result, int size);

    [DllImport("d3dcompiler_47.dll", CharSet = CharSet.Ansi)]
    private static extern int D3DCompile(byte* data, nuint size, IntPtr filename, IntPtr defines, IntPtr include,
        string entry, string target, uint flags, uint effectFlags, out IntPtr code, out IntPtr errors);
}
