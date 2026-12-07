using System;
using System.Collections.Generic;
using System.Linq;

namespace OmniTab.Core;

/// <summary>One panel of the open switcher: its monitor, the windows it lists and which is selected.</summary>
public sealed class PanelList
{
    internal PanelList(MonitorInfo monitor, IReadOnlyList<WindowInfo> windows, Selection selection)
    {
        Monitor = monitor;
        Windows = windows;
        Selection = selection;
    }

    /// <summary>The monitor the panel shows on.</summary>
    public MonitorInfo Monitor { get; }

    /// <summary>The windows it lists, in the switcher's order.</summary>
    public IReadOnlyList<WindowInfo> Windows { get; }

    /// <summary>Which of them is selected; one selection for every panel when they all list every window.</summary>
    public Selection Selection { get; }

    /// <summary>The selected window; null when the panel lists none.</summary>
    public WindowInfo? Selected => Selection.Index >= 0 ? Windows[Selection.Index] : null;
}

/// <summary>
/// The open switcher's panels, which windows each lists and which is selected. Every panel
/// lists every window, and they share one selection; with the window filter each lists only
/// the windows on its own monitor and keeps its own selection, and only the active panel
/// shows it. The keys move the selection of the active panel: the one on the mouse's
/// monitor, whose rows Up and Down follow.
/// </summary>
public sealed class SwitcherLists
{
    private SwitcherLists(IReadOnlyList<PanelList> panels, PanelList? active, bool isFiltered)
    {
        Panels = panels;
        Active = active;
        IsFiltered = isFiltered;
    }

    /// <summary>The panels, one per monitor the settings choose (<see cref="PanelMonitors"/>).</summary>
    public IReadOnlyList<PanelList> Panels { get; }

    /// <summary>
    /// The panel the keys act on: the one on the mouse's monitor; at the start, without one
    /// there, the primary monitor's, else the first. Null when there are no panels.
    /// </summary>
    public PanelList? Active { get; private set; }

    /// <summary>The window releasing Alt switches to: the active panel's selected one; null for none.</summary>
    public WindowInfo? Selected => Active?.Selected;

    /// <summary>Whether each panel lists only the windows on its own monitor (the window filter).</summary>
    public bool IsFiltered { get; }

    /// <summary>
    /// Whether the selection shown moves with the mouse to another panel: with the window
    /// filter and more than one panel. Without the filter the panels share one selection, so
    /// only the rows Up and Down follow change with <see cref="Active"/>.
    /// </summary>
    public bool FollowsMouse => IsFiltered && Panels.Count > 1;

    /// <summary>The switcher's panels and selections at an Alt+Tab.</summary>
    /// <param name="windows">The windows that get a tile, in the switcher's order.</param>
    /// <param name="monitors">The monitors, in Windows' order.</param>
    /// <param name="settings">The display mode.</param>
    /// <param name="cursorMonitor">The monitor the mouse is on; 0 when unknown.</param>
    /// <param name="frontMonitor">The monitor of the window in front when it has a tile; else 0.</param>
    /// <param name="frontIsFirst">Whether the first window is the window in front.</param>
    /// <param name="backward">Opened with Alt+Shift+Tab.</param>
    public static SwitcherLists Open(
        IReadOnlyList<WindowInfo> windows,
        IReadOnlyList<MonitorInfo> monitors,
        Settings settings,
        nint cursorMonitor,
        nint frontMonitor,
        bool frontIsFirst,
        bool backward)
    {
        IReadOnlyList<MonitorInfo> chosen = PanelMonitors.Choose(monitors, settings, cursorMonitor, frontMonitor);
        List<PanelList> panels;
        if (settings.OnlyWindowsOnThisMonitor)
        {
            // Each starts one step from the window in front if that's on its monitor, so on its
            // second window, else on its first. A window on a monitor without a panel is left out.
            nint front = frontIsFirst && windows.Count > 0 ? windows[0].Handle : 0;
            panels = chosen.Select(monitor =>
            {
                List<WindowInfo> own = windows.Where(window => window.Monitor == monitor.Handle).ToList();
                bool ownFrontIsFirst = own.Count > 0 && own[0].Handle == front;
                return new PanelList(monitor, own, new Selection(own.Count, ownFrontIsFirst, backward));
            }).ToList();
        }
        else
        {
            Selection shared = new(windows.Count, frontIsFirst, backward);
            panels = chosen.Select(monitor => new PanelList(monitor, windows, shared)).ToList();
        }

        PanelList? active = Find(panels, cursorMonitor)
            ?? panels.FirstOrDefault(panel => panel.Monitor.IsPrimary)
            ?? panels.FirstOrDefault();
        return new SwitcherLists(panels, active, settings.OnlyWindowsOnThisMonitor);
    }

    /// <summary>The tile a panel shows as selected; -1 for none. With the window filter only the active panel shows one.</summary>
    public int ShownSelection(PanelList panel)
    {
        return !IsFiltered || panel == Active ? panel.Selection.Index : -1;
    }

    /// <summary>
    /// The mouse is on this monitor: its panel becomes the active one. Nothing changes when
    /// that monitor has no panel. True when the active panel changed.
    /// </summary>
    public bool Follow(nint cursorMonitor)
    {
        PanelList? panel = Find(Panels, cursorMonitor);
        if (panel == null || panel == Active)
        {
            return false;
        }

        Active = panel;
        return true;
    }

    /// <summary>Selects the active panel's next window; after the last one comes the first.</summary>
    public void MoveForward()
    {
        Active?.Selection.MoveForward();
    }

    /// <summary>Selects the active panel's window before; before the first one comes the last.</summary>
    public void MoveBack()
    {
        Active?.Selection.MoveBack();
    }

    /// <summary>Selects the active panel's window at this place in its list; nothing changes for a place outside it.</summary>
    public void MoveTo(int index)
    {
        Active?.Selection.MoveTo(index);
    }

    /// <summary>The window each panel has selected, once each, the active panel's first; for <see cref="Reselect"/>.</summary>
    public IReadOnlyList<nint> SelectedWindows()
    {
        return Panels.Where(panel => panel != Active).Prepend(Active)
            .Select(panel => panel?.Selected?.Handle ?? 0)
            .Where(handle => handle != 0)
            .Distinct()
            .ToList();
    }

    /// <summary>
    /// For the switcher shown again after a display change: each panel selects the first of
    /// these windows it lists (<see cref="SelectedWindows"/> of the switcher before), so the
    /// active panel's choice wins; a panel that lists none of them keeps its start.
    /// </summary>
    public void Reselect(IReadOnlyList<nint> windows)
    {
        foreach (PanelList panel in Panels)
        {
            foreach (nint handle in windows)
            {
                int index = panel.Windows.ToList().FindIndex(window => window.Handle == handle);
                if (index >= 0)
                {
                    panel.Selection.MoveTo(index);
                    break;
                }
            }
        }
    }

    /// <summary>
    /// The switcher after a window closed: the same panels on the same monitors, the same one
    /// active, listing these windows (read again). Each panel keeps its selected window, or its
    /// place when that window is gone: so the next tile, or the last one when it was the last.
    /// </summary>
    /// <param name="windows">The windows that get a tile, in the switcher's order.</param>
    public SwitcherLists WithWindows(IReadOnlyList<WindowInfo> windows)
    {
        Selection? shared = IsFiltered ? null : new Selection(windows.Count, frontIsFirst: false);
        List<PanelList> panels = [];
        PanelList? active = null;
        foreach (PanelList before in Panels)
        {
            IReadOnlyList<WindowInfo> own = IsFiltered
                ? windows.Where(window => window.Monitor == before.Monitor.Handle).ToList()
                : windows;
            Selection selection = shared ?? new Selection(own.Count, frontIsFirst: false);
            int kept = before.Selected is WindowInfo selected ? IndexOf(own, selected.Handle) : 0;
            selection.MoveTo(kept >= 0 ? kept : Math.Min(before.Selection.Index, own.Count - 1));
            PanelList panel = new(before.Monitor, own, selection);
            panels.Add(panel);
            if (before == Active)
            {
                active = panel;
            }
        }

        return new SwitcherLists(panels, active, IsFiltered);
    }

    private static int IndexOf(IReadOnlyList<WindowInfo> windows, nint handle)
    {
        for (int i = 0; i < windows.Count; i++)
        {
            if (windows[i].Handle == handle)
            {
                return i;
            }
        }

        return -1;
    }

    private static PanelList? Find(IReadOnlyList<PanelList> panels, nint monitor)
    {
        return monitor == 0 ? null : panels.FirstOrDefault(panel => panel.Monitor.Handle == monitor);
    }
}
