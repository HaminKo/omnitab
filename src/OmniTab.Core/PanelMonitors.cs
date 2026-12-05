using System.Collections.Generic;
using System.Linq;

namespace OmniTab.Core;

/// <summary>Which monitors get a panel at an Alt+Tab.</summary>
public static class PanelMonitors
{
    /// <summary>
    /// Every monitor; in active-monitor mode only the active one: the mouse's, or the
    /// monitor of the window in front when that has a tile. A monitor Windows can't name
    /// falls back to the mouse's, then the primary.
    /// </summary>
    /// <param name="monitors">The monitors, in Windows' order.</param>
    /// <param name="settings">The display mode.</param>
    /// <param name="cursorMonitor">The monitor the mouse is on; 0 when unknown.</param>
    /// <param name="frontMonitor">The monitor of the window in front when it has a tile; else 0.</param>
    public static IReadOnlyList<MonitorInfo> Choose(
        IReadOnlyList<MonitorInfo> monitors, Settings settings, nint cursorMonitor, nint frontMonitor)
    {
        if (settings.Monitors == MonitorMode.All || monitors.Count == 0)
        {
            return monitors;
        }

        MonitorInfo active = (settings.ActiveMonitor == ActiveMonitorMode.Foreground ? Find(monitors, frontMonitor) : null)
            ?? Find(monitors, cursorMonitor)
            ?? monitors.FirstOrDefault(monitor => monitor.IsPrimary)
            ?? monitors[0];
        return [active];
    }

    private static MonitorInfo? Find(IReadOnlyList<MonitorInfo> monitors, nint handle)
    {
        return handle == 0 ? null : monitors.FirstOrDefault(monitor => monitor.Handle == handle);
    }
}
