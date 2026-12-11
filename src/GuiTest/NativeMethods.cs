using System.Runtime.InteropServices;

namespace GuiTest;

/// <summary>The Win32 functions the test works OmniTab's windows with, declared by hand.</summary>
internal static class NativeMethods
{
    // The parent of message-only windows, such as the test copy's command window.
    public const nint HWND_MESSAGE = -3;

    public const int SW_SHOWMINNOACTIVE = 7;

    // Sent by Windows to top-level windows when the monitors changed.
    public const int WM_DISPLAYCHANGE = 0x007E;

    // Sent by Windows to top-level windows when a setting changed; with SPI_SETWORKAREA, a
    // monitor's work area (the taskbar appeared, moved or changed size).
    public const int WM_SETTINGCHANGE = 0x001A;
    public const nint SPI_SETWORKAREA = 0x002F;
    public const uint SMTO_ABORTIFHUNG = 0x0002;

    public const uint MONITOR_DEFAULTTONEAREST = 2;
    public const int MDT_EFFECTIVE_DPI = 0;

    // A window's backdrop, and Windows' acrylic as one.
    public const int DWMWA_SYSTEMBACKDROP_TYPE = 38;
    public const int DWMSBT_TRANSIENTWINDOW = 3;

    // For SetWindowPos: above every window that isn't topmost, and the place only.
    public const nint HWND_TOPMOST = -1;
    public const uint SWP_NOSIZE = 0x0001;
    public const uint SWP_NOACTIVATE = 0x0010;

    public delegate bool EnumWindowsProc(nint hwnd, nint lParam);

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct POINT
    {
        public int X;
        public int Y;
    }

    [DllImport("user32.dll")]
    public static extern nint MonitorFromPoint(POINT pt, uint dwFlags);

    // Returns an HRESULT, 0 on success.
    [DllImport("shcore.dll")]
    public static extern int GetDpiForMonitor(nint hmonitor, int dpiType, out uint dpiX, out uint dpiY);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool PostMessageW(nint hWnd, int msg, nint wParam, nint lParam);

    // Returns 0 when the window didn't answer in time, or its program hangs.
    [DllImport("user32.dll")]
    public static extern nint SendMessageTimeoutW(
        nint hWnd, int msg, nint wParam, nint lParam, uint fuFlags, uint uTimeout, out nint lpdwResult);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern nint FindWindowExW(nint hWndParent, nint hWndChildAfter, string? lpszClass, string? lpszWindow);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, nint lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetWindowTextW(nint hWnd, char[] lpString, int nMaxCount);

    [DllImport("user32.dll")]
    public static extern uint GetWindowThreadProcessId(nint hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool IsWindowVisible(nint hWnd);

    [DllImport("user32.dll")]
    public static extern nint GetForegroundWindow();

    [DllImport("dwmapi.dll")]
    public static extern int DwmGetWindowAttribute(nint hwnd, int dwAttribute, out int pvAttribute, int cbAttribute);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetWindowRect(nint hWnd, out RECT lpRect);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool SetForegroundWindow(nint hWnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool ShowWindowAsync(nint hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool IsIconic(nint hWnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool IsWindow(nint hWnd);

    // On a thread that isn't in front, only that thread's active window changes.
    [DllImport("user32.dll")]
    public static extern nint SetActiveWindow(nint hWnd);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool SetWindowPos(nint hWnd, nint hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

    /// <summary>The process that made the window; 0 when the window is gone.</summary>
    public static uint ProcessOf(nint hwnd)
    {
        return GetWindowThreadProcessId(hwnd, out uint process) != 0 ? process : 0;
    }

    /// <summary>The window's title, up to 255 characters.</summary>
    public static string TitleOf(nint hwnd)
    {
        char[] buffer = new char[256];
        int length = GetWindowTextW(hwnd, buffer, buffer.Length);
        return new string(buffer, 0, length);
    }
}
