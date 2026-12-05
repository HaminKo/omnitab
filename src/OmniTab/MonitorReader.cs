using System.Collections.Generic;
using System.Runtime.InteropServices;
using OmniTab.Core;
using static OmniTab.NativeMethods;

namespace OmniTab;

/// <summary>Reads the monitors into plain records for Core.</summary>
internal static class MonitorReader
{
    /// <summary>The monitors, in Windows' order; a monitor that went away meanwhile is left out.</summary>
    public static IReadOnlyList<MonitorInfo> ReadAll()
    {
        List<MonitorInfo> monitors = [];
        EnumDisplayMonitors(0, 0, (monitor, _, _, _) =>
        {
            if (Read(monitor) is MonitorInfo info)
            {
                monitors.Add(info);
            }

            return true;
        }, 0);
        return monitors;
    }

    /// <summary>The monitor the mouse cursor is on, or the nearest one; 0 if Windows can't say.</summary>
    public static nint UnderCursor()
    {
        return GetCursorPos(out POINT point) ? MonitorFromPoint(point, MONITOR_DEFAULTTONEAREST) : 0;
    }

    /// <summary>
    /// The monitor a window is on, or the nearest one: of several, the one with most of it;
    /// for a minimized window, where it was before. 0 if Windows can't say.
    /// </summary>
    public static nint OfWindow(nint hwnd)
    {
        return hwnd == 0 ? 0 : MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);
    }

    private static MonitorInfo? Read(nint monitor)
    {
        MONITORINFO info = new() { cbSize = Marshal.SizeOf<MONITORINFO>() };
        if (!GetMonitorInfoW(monitor, ref info) || GetDpiForMonitor(monitor, MDT_EFFECTIVE_DPI, out uint dpi, out _) != 0)
        {
            return null;
        }

        return new MonitorInfo(monitor, ToPixelRect(info.rcMonitor), ToPixelRect(info.rcWork), (int)dpi, (info.dwFlags & MONITORINFOF_PRIMARY) != 0);
    }

    private static PixelRect ToPixelRect(RECT rect)
    {
        return new PixelRect(rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top);
    }
}
