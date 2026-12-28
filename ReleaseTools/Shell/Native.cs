using System.Runtime.InteropServices;
using System.Text;

namespace SteambirdsReleaseTools;

// The few things Windows does not offer through WinForms: the dark title bar, bringing windows to the front, the
// taskbar flash, and finding the windows a script opened.
internal static class Native
{
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
    [DllImport("user32.dll")] private static extern bool AllowSetForegroundWindow(int processId);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr window, int command);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc callback, IntPtr parameter);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr window, StringBuilder text, int max);
    [DllImport("user32.dll")] private static extern bool FlashWindowEx(ref FlashInfo info);
    [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr window, int message, int wParam, IntPtr lParam);

    private delegate bool EnumProc(IntPtr window, IntPtr parameter);

    [StructLayout(LayoutKind.Sequential)]
    private struct FlashInfo { public uint Size; public IntPtr Window; public uint Flags; public uint Count; public uint Timeout; }

    public static void AllowForeground(int processId = -1) => AllowSetForegroundWindow(processId);   // -1: any process

    public static void BringToFront(IntPtr window)
    {
        if (IsIconic(window)) ShowWindow(window, 9);   // SW_RESTORE
        SetForegroundWindow(window);
    }

    // Flashes the taskbar button until the window is focused.
    public static void Flash(IntPtr window)
    {
        if (GetForegroundWindow() == window) return;
        var info = new FlashInfo { Size = (uint)Marshal.SizeOf<FlashInfo>(), Window = window, Flags = 3 | 12, Count = uint.MaxValue };
        FlashWindowEx(ref info);
    }

    // Dark title bar in dark mode; on Windows 11 also the program's own header colour.
    public static void TitleBar(IntPtr window, bool dark, Color caption)
    {
        try
        {
            int on = dark ? 1 : 0;
            if (DwmSetWindowAttribute(window, 20, ref on, sizeof(int)) != 0) DwmSetWindowAttribute(window, 19, ref on, sizeof(int));
            int color = caption.R | (caption.G << 8) | (caption.B << 16);
            DwmSetWindowAttribute(window, 35, ref color, sizeof(int));   // DWMWA_CAPTION_COLOR (Windows 11)
        }
        catch (DllNotFoundException) { }
        // Windows 10 only repaints the bar when the window is activated again.
        if (GetForegroundWindow() == window)
        {
            SendMessage(window, 0x0086, 0, IntPtr.Zero);   // WM_NCACTIVATE
            SendMessage(window, 0x0086, 1, IntPtr.Zero);
        }
    }

    // The visible top-level windows of one process, with their titles.
    public static List<(IntPtr Handle, string Title)> WindowsOf(int processId)
    {
        var found = new List<(IntPtr, string)>();
        EnumWindows((window, _) =>
        {
            GetWindowThreadProcessId(window, out uint owner);
            if (owner != processId || !IsWindowVisible(window)) return true;
            var title = new StringBuilder(256);
            GetWindowText(window, title, title.Capacity);
            if (title.Length > 0) found.Add((window, title.ToString()));
            return true;
        }, IntPtr.Zero);
        return found;
    }
}
