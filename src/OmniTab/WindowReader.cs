using System.Collections.Generic;
using OmniTab.Core;
using static OmniTab.NativeMethods;

namespace OmniTab;

/// <summary>Reads all top-level windows into plain records for Core.</summary>
internal static class WindowReader
{
    /// <summary>All top-level windows, hidden ones included, front to back.</summary>
    /// <param name="onlyProcess">If not 0, only this process's windows (the GUI test's).</param>
    public static IReadOnlyList<WindowInfo> ReadAll(uint onlyProcess = 0)
    {
        List<WindowInfo> windows = [];
        EnumWindows((hwnd, _) =>
        {
            if (onlyProcess == 0 || (GetWindowThreadProcessId(hwnd, out uint process) != 0 && process == onlyProcess))
            {
                windows.Add(Read(hwnd));
            }

            return true;
        }, 0);
        return windows;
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
            Monitor = MonitorReader.OfWindow(hwnd),
        };
    }
}
