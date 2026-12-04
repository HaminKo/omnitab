using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Media;
using OmniTab.Core;

namespace OmniTab;

/// <summary>
/// The switcher's panels, one per monitor, all showing the same list and selection. Made at
/// start, and made again at an Alt+Tab when the monitors changed: one plugged in or out,
/// another scale or work area, another primary.
/// </summary>
internal sealed class Overlays
{
    private readonly bool _ignoresMouse;
    private List<Overlay> _overlays = [];
    private IReadOnlyList<MonitorInfo> _monitors = [];
    private IReadOnlyList<WindowInfo> _windows = [];

    /// <param name="ignoresMouse">For the GUI test's copy: <see cref="Overlay.IgnoresMouse"/>.</param>
    public Overlays(bool ignoresMouse)
    {
        _ignoresMouse = ignoresMouse;
        MakeFor(MonitorReader.ReadAll());
    }

    /// <summary>A tile was clicked on any panel: its place in the list.</summary>
    public event Action<int>? TileClicked;

    /// <summary>How many panels there are: one per monitor.</summary>
    public int Count => _overlays.Count;

    /// <summary>
    /// The rows Up and Down follow: those of the panel on the mouse's monitor, else of the
    /// first panel with tiles; null when no panel has any.
    /// </summary>
    public TileLayout? Rows
    {
        get
        {
            nint underCursor = MonitorReader.UnderCursor();
            return _overlays.FirstOrDefault(overlay => overlay.Monitor.Handle == underCursor && overlay.Layout != null)?.Layout
                ?? _overlays.FirstOrDefault(overlay => overlay.Layout != null)?.Layout;
        }
    }

    /// <summary>
    /// Lays out every monitor's panel, still hidden, after making the panels again if the
    /// monitors changed. False when no panel has anything to show.
    /// </summary>
    /// <param name="windows">The windows, in the switcher's order.</param>
    /// <param name="selected">The selected window's place in the list.</param>
    public bool Prepare(IReadOnlyList<WindowInfo> windows, int selected)
    {
        IReadOnlyList<MonitorInfo> monitors = MonitorReader.ReadAll();
        if (!monitors.SequenceEqual(_monitors))
        {
            MakeFor(monitors);
        }

        _windows = windows;
        bool any = false;
        foreach (Overlay overlay in _overlays)
        {
            any |= overlay.Prepare(windows, selected);
        }

        return any;
    }

    /// <summary>
    /// Reads the windows' icons, once for all panels, and shows the prepared panels. The icons
    /// wait until now, so a quick Alt+Tab doesn't read them.
    /// </summary>
    public void Reveal()
    {
        List<Overlay> prepared = _overlays.Where(overlay => overlay.Layout != null).ToList();
        if (prepared.Count == 0)
        {
            return;
        }

        // At the largest scale; WPF shrinks them on the other monitors.
        int pixels = Overlay.IconPixels(prepared.Max(overlay => overlay.Monitor.Scale));
        HashSet<uint> slowThreads = [];
        List<ImageSource?> icons = _windows.Select(window => (ImageSource?)IconReader.Read(window.Handle, pixels, slowThreads)).ToList();
        foreach (Overlay overlay in prepared)
        {
            overlay.Reveal(icons);
            NoteScale(overlay);
        }
    }

    /// <summary>Hides every panel and lets go of their thumbnails.</summary>
    public void Dismiss()
    {
        foreach (Overlay overlay in _overlays)
        {
            overlay.Dismiss();
        }
    }

    /// <summary>Moves the selection border to the tile at this place in the list, on every panel.</summary>
    public void Select(int index)
    {
        foreach (Overlay overlay in _overlays)
        {
            overlay.Select(index);
        }
    }

    /// <summary>For the GUI test: as a click on the tile at this place in the list, on a shown panel.</summary>
    public void ClickTile(int index)
    {
        _overlays.FirstOrDefault(overlay => overlay.IsVisible)?.ClickTile(index);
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

    // One panel per monitor; the old panels are closed.
    private void MakeFor(IReadOnlyList<MonitorInfo> monitors)
    {
        List<Overlay> old = _overlays;
        _overlays = monitors.Select(Make).ToList();
        _monitors = monitors;
        foreach (Overlay overlay in old)
        {
            overlay.Dismiss();
            overlay.Close();
        }

        if (old.Count > 0)
        {
            Console.WriteLine($"    The monitors changed: the panels were made again, for {monitors.Count} monitors.");
        }
    }

    private Overlay Make(MonitorInfo monitor)
    {
        Overlay overlay = new(monitor) { IgnoresMouse = _ignoresMouse };
        overlay.TileClicked += index => TileClicked?.Invoke(index);
        return overlay;
    }
}
