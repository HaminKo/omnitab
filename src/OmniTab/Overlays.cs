using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows.Media;
using OmniTab.Core;

namespace OmniTab;

/// <summary>
/// The switcher's panels, one per monitor, each showing its list and selection from
/// <see cref="SwitcherLists"/>; in active-monitor mode only the active monitor's shows; with
/// the window filter, a monitor without windows says so. Made
/// at start, and brought up to date when the monitors changed: 1 s after a display or
/// work-area change, or at an Alt+Tab before that. A monitor that's the same screen as before
/// (<see cref="MonitorInfo.IsSameScreen"/>: only its work area may differ) keeps its panel;
/// one plugged in, or with another handle, place or scale, gets a new panel, the spare if
/// there is one; a gone one's is closed.
/// </summary>
internal sealed class Overlays
{
    private readonly bool _ignoresMouse;
    private List<Overlay> _overlays = [];

    // A hidden panel without a monitor, made before it's needed: right after a monitor is
    // plugged in, making a window takes about 1 s (To do 13), so a new monitor takes this one.
    // Made at start, and again by MakeSpare after one was used; null meanwhile.
    private Overlay? _spare;

    // For the GUI test (CountEveryMonitorAsNew): the next time the monitors are read, every
    // one counts as new.
    private bool _everyMonitorNew;

    // The panels this switch uses, with what each lists; chosen at Prepare.
    private List<(Overlay Overlay, PanelList Panel)> _used = [];
    private SwitcherLists? _lists;
    private IReadOnlyList<MonitorInfo> _monitors = [];

    // The icons read in this switch, by window, null for none: laid out again after a window
    // closed, the panels don't wait for a slow program's icon again.
    private readonly Dictionary<nint, ImageSource?> _icons = [];

    /// <param name="ignoresMouse">For the GUI test's copy: <see cref="Overlay.IgnoresMouse"/>.</param>
    public Overlays(bool ignoresMouse)
    {
        _ignoresMouse = ignoresMouse;
        UseMonitors(MonitorReader.ReadAll());
        MakeSpare();
    }

    /// <summary>A tile was clicked on any panel, elsewhere than on its X: its window.</summary>
    public event Action<WindowInfo>? TileClicked;

    /// <summary>A tile's X was clicked on any panel: the tile's window.</summary>
    public event Action<WindowInfo>? CloseClicked;

    /// <summary>A new monitor took the spare panel, so a new spare is due (<see cref="MakeSpare"/>).</summary>
    public event Action? SpareTaken;

    /// <summary>How many panels this switch uses: one per monitor, or the active monitor's.</summary>
    public int Count => _used.Count;

    /// <summary>Whether a panel of this switch shows.</summary>
    public bool IsShown => _used.Any(used => used.Overlay.IsVisible);

    /// <summary>
    /// Makes a spare panel if there's none, and logs how long that took, so the log shows when
    /// making a window is quick again after a monitor was plugged in.
    /// </summary>
    public void MakeSpare()
    {
        if (_spare != null)
        {
            return;
        }

        PartTimes parts = new();
        _spare = NewPanel(parts);
        Console.WriteLine($"{DateTime.Now:HH:mm:ss.fff} Spare panel made in {parts.Milliseconds} ms ({parts}).");
    }

    /// <summary>
    /// Whether the monitors now differ from the ones <see cref="ReadMonitors"/> last gave, the
    /// open switcher's; the panels stay as they are.
    /// </summary>
    public bool MonitorsDiffer()
    {
        return _everyMonitorNew || !MonitorReader.ReadAll().SequenceEqual(_monitors);
    }

    /// <summary>
    /// For the GUI test, whose display changes leave the monitors as they are: the next
    /// <see cref="ReadMonitors"/> counts every monitor as new, so each gets a new panel, the
    /// first the spare.
    /// </summary>
    public void CountEveryMonitorAsNew()
    {
        _everyMonitorNew = true;
    }

    /// <summary>The monitors, read again; the panels are brought up to date first if they changed.</summary>
    public IReadOnlyList<MonitorInfo> ReadMonitors()
    {
        return ReadMonitors(out _);
    }

    /// <inheritdoc cref="ReadMonitors()"/>
    /// <param name="changed">Whether the monitors changed, so the panels were brought up to date.</param>
    public IReadOnlyList<MonitorInfo> ReadMonitors(out bool changed)
    {
        IReadOnlyList<MonitorInfo> monitors = MonitorReader.ReadAll();
        changed = _everyMonitorNew || !monitors.SequenceEqual(_monitors);
        if (changed)
        {
            UseMonitors(monitors);
        }

        return _monitors;
    }

    /// <summary>
    /// Lays out the switcher's panels, each with its own list: still hidden at an Alt+Tab, in
    /// place when laid out again after a window closed or a key typed. Once a key was typed,
    /// each panel shows the search line at its top. A panel without tiles says "No windows
    /// match" while searching; else, with the window filter, that its monitor has no windows;
    /// else, once typed (the text erased, or no windows at all), "No windows match" too, as the
    /// switcher then stays open after Alt's release and must show; else it hides. False when no
    /// panel has anything to show.
    /// </summary>
    /// <param name="lists">The panels and what they list, for the monitors <see cref="ReadMonitors"/> gave.</param>
    /// <param name="look">The panels' background and colours.</param>
    public bool Prepare(SwitcherLists lists, PanelLook look)
    {
        _used = [];
        _lists = lists;
        bool any = false;
        string? emptyText = lists.IsSearching ? Overlay.NoMatchText
            : lists.IsFiltered ? Overlay.NoWindowsText
            : lists.HasTyped ? Overlay.NoMatchText
            : null;
        string? search = lists.HasTyped ? lists.Search : null;
        foreach (PanelList panel in lists.Panels)
        {
            if (_overlays.FirstOrDefault(overlay => overlay.Monitor == panel.Monitor) is Overlay overlay)
            {
                _used.Add((overlay, panel));
                if (overlay.Prepare(panel.Windows, lists.ShownSelection(panel), emptyText, search, look))
                {
                    any = true;
                }
                else
                {
                    overlay.Dismiss();
                }
            }
        }

        return any;
    }

    /// <summary>
    /// Reads the windows' icons, once for all panels, and shows the prepared panels. The icons
    /// wait until now, so a quick Alt+Tab doesn't read them. Returns, for the log, how long
    /// reading the icons took, and with more than one panel each one's time to show, by its
    /// monitor's top-left corner, as after plugging in a monitor its new panel may be slow to
    /// show the first time (To do 13); empty with one panel.
    /// </summary>
    public (TimeSpan Icons, string EachPanel) Reveal()
    {
        List<(Overlay Overlay, PanelList Panel)> prepared = _used.Where(used => used.Overlay.IsPrepared).ToList();
        if (prepared.Count == 0)
        {
            return (TimeSpan.Zero, "");
        }

        // At the largest scale; WPF shrinks them on the other monitors.
        long start = Stopwatch.GetTimestamp();
        int pixels = Overlay.IconPixels(prepared.Max(used => used.Overlay.Monitor.Scale));
        HashSet<uint> slowThreads = [];
        foreach (WindowInfo window in prepared.SelectMany(used => used.Panel.Windows))
        {
            if (!_icons.ContainsKey(window.Handle))
            {
                _icons[window.Handle] = IconReader.Read(window.Handle, pixels, slowThreads);
            }
        }

        TimeSpan icons = Stopwatch.GetElapsedTime(start);
        List<string> eachPanel = [];
        foreach ((Overlay overlay, PanelList panel) in prepared)
        {
            long shown = Stopwatch.GetTimestamp();
            overlay.Reveal(panel.Windows.Select(window => _icons[window.Handle]).ToList());
            PixelRect bounds = overlay.Monitor.Bounds;
            eachPanel.Add($"{bounds.X},{bounds.Y} {Stopwatch.GetElapsedTime(shown).TotalMilliseconds:0} ms");
            NoteScale(overlay);
        }

        return (icons, eachPanel.Count > 1 ? string.Join("; ", eachPanel) : "");
    }

    /// <summary>Hides every panel and lets go of their thumbnails and icons.</summary>
    public void Dismiss()
    {
        foreach (Overlay overlay in _overlays)
        {
            overlay.Dismiss();
        }

        _icons.Clear();
    }

    /// <summary>Moves each panel's selection border to the tile it shows as selected.</summary>
    public void ShowSelection()
    {
        foreach ((Overlay overlay, PanelList panel) in _used)
        {
            overlay.Select(_lists?.ShownSelection(panel) ?? -1);
        }
    }

    /// <summary>The rows of this panel's tiles, for Up and Down; null when it shows none.</summary>
    public TileLayout? RowsOf(PanelList panel)
    {
        return _used.FirstOrDefault(used => used.Panel == panel).Overlay?.Layout;
    }

    /// <summary>
    /// For the GUI test: as a click on the tile at this place in its list, or on its X, on the
    /// active panel (the mouse's monitor's) if it shows, else on a shown one.
    /// </summary>
    public void ClickTile(int index, bool onClose)
    {
        Overlay? active = _used.FirstOrDefault(used => used.Panel == _lists?.Active && used.Overlay.IsVisible).Overlay;
        (active ?? _overlays.FirstOrDefault(overlay => overlay.IsVisible))?.ClickTile(index, onClose);
    }

    /// <summary>
    /// For the GUI test's screenshot: shows the tile at this place in its list as under the
    /// mouse, or with the mouse on its X, on every shown panel, so the screenshot's has it
    /// wherever the user's mouse is.
    /// </summary>
    public void HoverTile(int index, bool onClose)
    {
        foreach ((Overlay overlay, _) in _used)
        {
            overlay.HoverTile(index, onClose);
        }
    }

    // A shown panel has its monitor's scale in WPF (docs/research/overlay.md); it's stretched
    // to fit if not, which may look blurred, so it's worth a line.
    private static void NoteScale(Overlay overlay)
    {
        double drawn = overlay.DrawScale;
        if (drawn != overlay.Monitor.Scale)
        {
            Console.WriteLine(
                $"    The panel on the monitor at {overlay.Monitor.Bounds.X},{overlay.Monitor.Bounds.Y} shows at WPF's scale "
                + $"{drawn:0.00}, but the monitor's is {overlay.Monitor.Scale:0.00}; stretched to fit.");
        }
    }

    // One panel per monitor, in Windows' order: the same screen as before keeps its panel, with
    // its new work area; another gets a new one, the spare if there is one; the panels of
    // monitors gone are closed. Making all of them again took 0.15 to 1.3 s on four monitors
    // after a change (To do 11), so the log says which panels were kept, made and closed, and
    // how long that took; a new panel also how long each part of making it took (To do 13). At
    // start too, as the time to compare with.
    private void UseMonitors(IReadOnlyList<MonitorInfo> monitors)
    {
        long start = Stopwatch.GetTimestamp();
        List<Overlay> gone = [.. _overlays];
        List<Overlay> overlays = new(monitors.Count);
        List<string> lines = [];
        int keptCount = 0;
        bool spareTaken = false;
        foreach (MonitorInfo monitor in monitors)
        {
            if (!_everyMonitorNew && gone.FirstOrDefault(overlay => overlay.Monitor.IsSameScreen(monitor)) is Overlay kept)
            {
                PixelRect work = kept.Monitor.WorkArea;
                lines.Add(work == monitor.WorkArea
                    ? $"      Kept: {Describe(monitor)}"
                    : $"      Kept: {Describe(monitor)}; its work area was {work.Width}x{work.Height} at {work.X},{work.Y}");
                gone.Remove(kept);
                kept.KeepOn(monitor);
                overlays.Add(kept);
                keptCount++;
            }
            else
            {
                PartTimes parts = new();
                Overlay? spare = _spare;
                _spare = null;
                spareTaken |= spare != null;
                Overlay overlay = spare ?? NewPanel(parts);
                overlay.MoveTo(monitor, parts);
                overlays.Add(overlay);
                lines.Add(spare != null
                    ? $"      New:  {Describe(monitor)}; the spare panel, moved there in {parts.Milliseconds} ms"
                    : $"      New:  {Describe(monitor)}; made in {parts.Milliseconds} ms ({parts})");
            }
        }

        long made = Stopwatch.GetTimestamp();
        _everyMonitorNew = false;
        bool atStart = _overlays.Count == 0;
        _overlays = overlays;
        _used = [];
        _monitors = monitors;
        foreach (Overlay overlay in gone)
        {
            lines.Add($"      Gone: {Describe(overlay.Monitor)}");
            overlay.Dismiss();
            overlay.Close();
        }

        Console.WriteLine(atStart
            ? $"Panels made at start: {overlays.Count} in {Stopwatch.GetElapsedTime(start, made).TotalMilliseconds:0} ms."
            : $"    The monitors changed: {keptCount} panels kept, {overlays.Count - keptCount} made in {Stopwatch.GetElapsedTime(start, made).TotalMilliseconds:0} ms"
                + $"{(spareTaken ? " (one of them the spare, only moved)" : "")}, {gone.Count} closed in {Stopwatch.GetElapsedTime(made).TotalMilliseconds:0} ms.");
        foreach (string line in lines)
        {
            Console.WriteLine(line);
        }

        if (spareTaken)
        {
            SpareTaken?.Invoke();
        }
    }

    private static string Describe(MonitorInfo monitor)
    {
        PixelRect bounds = monitor.Bounds;
        PixelRect work = monitor.WorkArea;
        return $"monitor {monitor.Handle:X}, {bounds.Width}x{bounds.Height} at {bounds.X},{bounds.Y}, "
            + $"work area {work.Width}x{work.Height} at {work.X},{work.Y}, {monitor.Dpi * 100 / 96} %{(monitor.IsPrimary ? ", primary" : "")}";
    }

    // Hidden at the primary monitor's corner, without a monitor yet (Overlay.MoveTo).
    private Overlay NewPanel(PartTimes parts)
    {
        Overlay overlay = new(parts) { IgnoresMouse = _ignoresMouse };
        overlay.TileClicked += index => Raise(TileClicked, overlay, index);
        overlay.CloseClicked += index => Raise(CloseClicked, overlay, index);
        return overlay;
    }

    // With the window of the tile at this place in this panel's list.
    private void Raise(Action<WindowInfo>? clicked, Overlay overlay, int index)
    {
        PanelList? panel = _used.FirstOrDefault(used => used.Overlay == overlay).Panel;
        if (panel != null && index >= 0 && index < panel.Windows.Count)
        {
            clicked?.Invoke(panel.Windows[index]);
        }
    }
}
