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
/// monitor, whose rows Up and Down follow. A search, typed while switching, leaves only the
/// windows whose title or program's name holds it.
/// </summary>
public sealed class SwitcherLists
{
    // Every window that gets a tile, searched or not, in the switcher's order.
    private readonly IReadOnlyList<WindowInfo> _all;

    // The window in front at the Alt+Tab when it was the first in that list; else 0. Each
    // selection starts one step from it; after it closed (WithWindows), from no window.
    private readonly nint _front;

    private SwitcherLists(
        IReadOnlyList<PanelList> panels,
        PanelList? active,
        bool isFiltered,
        IReadOnlyList<WindowInfo> all,
        nint front,
        string search,
        bool hasTyped)
    {
        Panels = panels;
        Active = active;
        IsFiltered = isFiltered;
        _all = all;
        _front = front;
        Search = search;
        HasTyped = hasTyped;
        Matches = Matching(all, search);
    }

    /// <summary>The panels, one per monitor the settings choose (<see cref="PanelMonitors"/>).</summary>
    public IReadOnlyList<PanelList> Panels { get; }

    /// <summary>
    /// The panel the keys act on: the one on the mouse's monitor; at the start, without one
    /// there, the primary monitor's, else the first. Null when there are no panels.
    /// </summary>
    public PanelList? Active { get; private set; }

    /// <summary>The window releasing Alt or Enter switches to: the active panel's selected one; null for none.</summary>
    public WindowInfo? Selected => Active?.Selected;

    /// <summary>Whether each panel lists only the windows on its own monitor (the window filter).</summary>
    public bool IsFiltered { get; }

    /// <summary>The text typed while switching, in lower case; empty for none.</summary>
    public string Search { get; }

    /// <summary>Whether a search was typed.</summary>
    public bool IsSearching => Search.Length > 0;

    /// <summary>
    /// Whether a key was typed in this switch: from then on the panels show the search line,
    /// also when Backspace emptied the text.
    /// </summary>
    public bool HasTyped { get; }

    /// <summary>The windows whose title or program's name holds the search, in the switcher's order; every window without one.</summary>
    public IReadOnlyList<WindowInfo> Matches { get; }

    /// <summary>How many windows get a tile, searched or not.</summary>
    public int WindowCount => _all.Count;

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
    /// <param name="filtered">Opened with the own-windows hotkey: each panel lists only its monitor's windows.</param>
    /// <param name="cursorMonitor">The monitor the mouse is on; 0 when unknown.</param>
    /// <param name="frontMonitor">The monitor of the window in front when it has a tile; else 0.</param>
    /// <param name="frontIsFirst">Whether the first window is the window in front.</param>
    /// <param name="backward">Opened with Alt+Shift+Tab.</param>
    public static SwitcherLists Open(
        IReadOnlyList<WindowInfo> windows,
        IReadOnlyList<MonitorInfo> monitors,
        Settings settings,
        bool filtered,
        nint cursorMonitor,
        nint frontMonitor,
        bool frontIsFirst,
        bool backward)
    {
        IReadOnlyList<MonitorInfo> chosen = PanelMonitors.Choose(monitors, settings, cursorMonitor, frontMonitor);
        nint front = frontIsFirst && windows.Count > 0 ? windows[0].Handle : 0;
        List<PanelList> panels = MakePanels(windows, chosen, filtered, front, backward);
        PanelList? active = Find(panels, cursorMonitor)
            ?? panels.FirstOrDefault(panel => panel.Monitor.IsPrimary)
            ?? panels.FirstOrDefault();
        return new SwitcherLists(panels, active, filtered, windows, front, "", hasTyped: false);
    }

    /// <summary>
    /// The switcher with this search: the same panels on the same monitors, the same one
    /// active, each listing only the windows that match the text (<see cref="IsMatch"/>);
    /// every window for an empty text. Each selection starts anew, one step from the window
    /// in front as at Alt+Tab: so on the first match, or on the second when the first is the
    /// window in front. Counts as typed (<see cref="HasTyped"/>), also with an empty text.
    /// </summary>
    /// <param name="search">The text typed so far.</param>
    public SwitcherLists WithSearch(string search)
    {
        string text = search.ToLowerInvariant();
        List<PanelList> panels = MakePanels(Matching(_all, text), Panels.Select(panel => panel.Monitor).ToList(), IsFiltered, _front, backward: false);
        return new SwitcherLists(panels, SamePanel(panels), IsFiltered, _all, _front, text, hasTyped: true);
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
    /// <param name="windows">The windows that get a tile, in the switcher's order; the search still applies.</param>
    public SwitcherLists WithWindows(IReadOnlyList<WindowInfo> windows)
    {
        IReadOnlyList<WindowInfo> matches = Matching(windows, Search);
        Selection? shared = IsFiltered ? null : new Selection(matches.Count, frontIsFirst: false);
        List<PanelList> panels = [];
        PanelList? active = null;
        foreach (PanelList before in Panels)
        {
            IReadOnlyList<WindowInfo> own = IsFiltered
                ? matches.Where(window => window.Monitor == before.Monitor.Handle).ToList()
                : matches;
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

        return new SwitcherLists(panels, active, IsFiltered, windows, _front, Search, HasTyped);
    }

    // One panel per monitor. With the window filter each lists the windows on its own monitor
    // and starts one step from the window in front if that's on its monitor, so on its second
    // window, else on its first; a window on a monitor without a panel is left out. Without it
    // they all list every window and share one selection.
    private static List<PanelList> MakePanels(
        IReadOnlyList<WindowInfo> windows,
        IReadOnlyList<MonitorInfo> monitors,
        bool filtered,
        nint front,
        bool backward)
    {
        Selection Start(IReadOnlyList<WindowInfo> list) => new(list.Count, list.Count > 0 && list[0].Handle == front, backward);

        if (filtered)
        {
            return monitors.Select(monitor =>
            {
                List<WindowInfo> own = windows.Where(window => window.Monitor == monitor.Handle).ToList();
                return new PanelList(monitor, own, Start(own));
            }).ToList();
        }

        Selection shared = Start(windows);
        return monitors.Select(monitor => new PanelList(monitor, windows, shared)).ToList();
    }

    /// <summary>
    /// Whether the window's title, its program's name or its program's file name holds the
    /// text, case ignored. "steam" finds Steam's "Friends List" window, "chrome" every Chrome
    /// window, whatever their titles.
    /// </summary>
    public static bool IsMatch(WindowInfo window, string search)
    {
        return window.Title.Contains(search, StringComparison.OrdinalIgnoreCase)
            || window.Program.Contains(search, StringComparison.OrdinalIgnoreCase)
            || window.ProgramFile.Contains(search, StringComparison.OrdinalIgnoreCase);
    }

    // The windows that match the text; all of them for an empty text.
    private static IReadOnlyList<WindowInfo> Matching(IReadOnlyList<WindowInfo> windows, string search)
    {
        return search.Length == 0 ? windows : windows.Where(window => IsMatch(window, search)).ToList();
    }

    // The panel among these, made in the same order as Panels, on the active panel's monitor.
    private PanelList? SamePanel(List<PanelList> panels)
    {
        int index = Active == null ? -1 : Panels.ToList().IndexOf(Active);
        return index >= 0 ? panels[index] : null;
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
