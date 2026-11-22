using System.Runtime.InteropServices;
using System.Text;

namespace MotionSickness.Common;

internal static class WindowCatalog
{
    internal static WindowChoice[] EnumerateTitledWindows(
        IntPtr excludedHandle = default,
        bool excludeCurrentProcess = false)
    {
        var windows = new List<WindowChoice>();
        uint currentProcessId = (uint)Environment.ProcessId;

        EnumWindows((handle, _) =>
        {
            if (handle == excludedHandle || !IsWindowVisible(handle))
                return true;

            if (excludeCurrentProcess)
            {
                GetWindowThreadProcessId(handle, out uint processId);
                if (processId == currentProcessId)
                    return true;
            }

            int length = GetWindowTextLength(handle);
            if (length <= 0)
                return true;

            var text = new StringBuilder(length + 1);
            GetWindowText(handle, text, text.Capacity);
            string title = text.ToString().Trim();
            if (title.Length > 0)
                windows.Add(new WindowChoice(handle, title));

            return true;
        }, IntPtr.Zero);

        return windows.ToArray();
    }

    private delegate bool EnumWindowsProc(IntPtr handle, IntPtr parameter);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr parameter);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(IntPtr handle);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowTextLength(IntPtr handle);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr handle, StringBuilder text, int count);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr handle, out uint processId);
}
