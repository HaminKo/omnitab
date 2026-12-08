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
/// at start, and made again when the monitors changed (one plugged in or out, another scale or
/// work area, another primary, or only another handle from Windows): 1 s after a display or
/// work-area change, or at an Alt+Tab before that.
/// </summary>
internal sealed class Overlays
{
    private readonly bool _ignoresMouse;
    private List<Overlay> _overlays = [];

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
        MakeFor(MonitorReader.ReadAll());
    }

    /// <summary>A tile was clicked on any panel, elsewhere than on its X: its window.</summary>
    public event Action<WindowInfo>? TileClicked;

    /// <summary>A tile's X was clicked on any panel: the tile's window.</summary>
    public event Action<WindowInfo>? CloseClicked;

    /// <summary>How many panels this switch uses: one per monitor, or the active monitor's.</summary>
    public int Count => _used.Count;

    /// <summary>Whether a panel of this switch shows.</summary>
    public bool IsShown => _used.Any(used => used.Overlay.IsVisible);

    /// <summary>The monitors, read again; the panels are made again first if they changed.</summary>
    public IReadOnlyList<MonitorInfo> ReadMonitors()
    {
        return ReadMonitors(out _);
    }

    /// <inheritdoc cref="ReadMonitors()"/>
    /// <param name="madeAgain">Whether the panels were made again.</param>
    public IReadOnlyList<MonitorInfo> ReadMonitors(out bool madeAgain)
    {
        IReadOnlyList<MonitorInfo> monitors = MonitorReader.ReadAll();
        madeAgain = !monitors.SequenceEqual(_monitors);
        if (madeAgain)
        {
            MakeFor(monitors);
        }

        return _monitors;
    }

    /// <summary>
    /// Lays out the switcher's panels, each with its own list: still hidden at an Alt+Tab, in
    /// place when laid out again after a window closed. A panel left with nothing to show
    /// hides. False when no panel has anything to show.
    /// </summary>
    /// <param name="lists">The panels and what they list, for the monitors <see cref="ReadMonitors"/> gave.</param>
    /// <param name="look">The panels' background and colours.</param>
    public bool Prepare(SwitcherLists lists, PanelLook look)
    {
        _used = [];
        _lists = lists;
        bool any = false;
        foreach (PanelList panel in lists.Panels)
        {
            if (_overlays.FirstOrDefault(overlay => overlay.Monitor == panel.Monitor) is Overlay overlay)
            {
                _used.Add((overlay, panel));
                if (overlay.Prepare(panel.Windows, lists.ShownSelection(panel), sayIfEmpty: lists.IsFiltered, look))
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
    /// wait until now, so a quick Alt+Tab doesn't read them. Returns how long reading the icons
    /// took, for the log.
    /// </summary>
    public TimeSpan Reveal()
    {
        List<(Overlay Overlay, PanelList Panel)> prepared = _used.Where(used => used.Overlay.IsPrepared).ToList();
        if (prepared.Count == 0)
        {
            return TimeSpan.Zero;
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
        foreach ((Overlay overlay, PanelList panel) in prepared)
        {
            overlay.Reveal(panel.Windows.Select(window => _icons[window.Handle]).ToList());
            NoteScale(overlay);
        }

        return icons;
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

    // One panel per monitor; the old panels are closed. Made again, the log says how long it
    // took and which monitors differed, as the first Alt+Tab after plugging in a monitor can
    // take seconds (To do 11).
    private void MakeFor(IReadOnlyList<MonitorInfo> monitors)
    {
        long start = Stopwatch.GetTimestamp();
        List<Overlay> old = _overlays;
        IReadOnlyList<MonitorInfo> before = _monitors;
        _overlays = monitors.Select(Make).ToList();
        long made = Stopwatch.GetTimestamp();
        _used = [];
        _monitors = monitors;
        foreach (Overlay overlay in old)
        {
            overlay.Dismiss();
            overlay.Close();
        }

        if (old.Count > 0)
        {
            Console.WriteLine(
                $"    The monitors changed: the panels were made again for {monitors.Count} monitors in {Stopwatch.GetElapsedTime(start, made).TotalMilliseconds:0} ms, "
                + $"the old ones closed in {Stopwatch.GetElapsedTime(made).TotalMilliseconds:0} ms.");
            foreach (MonitorInfo gone in before.Except(monitors))
            {
                Console.WriteLine($"      Gone: {Describe(gone)}");
            }

            foreach (MonitorInfo added in monitors.Except(before))
            {
                Console.WriteLine($"      New:  {Describe(added)}");
            }
        }
    }

    private static string Describe(MonitorInfo monitor)
    {
        PixelRect bounds = monitor.Bounds;
        PixelRect work = monitor.WorkArea;
        return $"monitor {monitor.Handle:X}, {bounds.Width}x{bounds.Height} at {bounds.X},{bounds.Y}, "
            + $"work area {work.Width}x{work.Height} at {work.X},{work.Y}, {monitor.Dpi * 100 / 96} %{(monitor.IsPrimary ? ", primary" : "")}";
    }

    private Overlay Make(MonitorInfo monitor)
    {
        Overlay overlay = new(monitor) { IgnoresMouse = _ignoresMouse };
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
