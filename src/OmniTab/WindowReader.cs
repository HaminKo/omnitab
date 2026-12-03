using System.Collections.Generic;
using System.Runtime.InteropServices;
using OmniTab.Core;
using static OmniTab.NativeMethods;

namespace OmniTab;

/// <summary>Reads all top-level windows into plain records for Core.</summary>
internal static class WindowReader
{
    /// <summary>All top-level windows, hidden ones included, front to back.</summary>
    public static IReadOnlyList<WindowInfo> ReadAll()
    {
        List<WindowInfo> windows = [];
        EnumWindows((hwnd, _) =>
        {
            windows.Add(Read(hwnd));
            return true;
        }, 0);
        return windows;
    }

    /// <summary>
    /// The window's size on screen without its invisible resize borders, or its restored size
    /// when minimized; 0 x 0 when it can't be read.
    /// </summary>
    public static PixelSize ReadSize(nint hwnd)
    {
        if (IsIconic(hwnd))
        {
            WINDOWPLACEMENT placement = new() { length = Marshal.SizeOf<WINDOWPLACEMENT>() };
            return GetWindowPlacement(hwnd, ref placement) ? SizeOf(placement.rcNormalPosition) : default;
        }

        return DwmGetWindowAttribute(hwnd, DWMWA_EXTENDED_FRAME_BOUNDS, out RECT bounds, Marshal.SizeOf<RECT>()) == 0
            ? SizeOf(bounds)
            : default;
    }

    private static PixelSize SizeOf(RECT rect)
    {
        return new PixelSize(rect.Right - rect.Left, rect.Bottom - rect.Top);
    }

    private static WindowInfo Read(nint hwnd)
    {
        bool visible = IsWindowVisible(hwnd);
        long exStyle = GetWindowLongPtr(hwnd, GWL_EXSTYLE);
        WindowInfo window = new()
        {
            Handle = hwnd,
            Owner = GetWindow(hwnd, GW_OWNER),
            LastActivePopup = GetLastActivePopup(hwnd),
            IsVisible = visible,
            IsToolWindow = (exStyle & WS_EX_TOOLWINDOW) != 0,
            IsAppWindow = (exStyle & WS_EX_APPWINDOW) != 0,
        };

        // Hidden windows only serve as owners, so the rest is read only for visible ones.
        if (!visible)
        {
            return window;
        }

        return window with
        {
            IsCloaked = DwmGetWindowAttribute(hwnd, DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0,
            Title = ReadText((buffer, size) => GetWindowTextW(hwnd, buffer, size)),
            ClassName = ReadText((buffer, size) => GetClassNameW(hwnd, buffer, size)),
        };
    }
}
