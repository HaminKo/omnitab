using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using OmniTab.Core;
using static OmniTab.NativeMethods;

namespace OmniTab;

/// <summary>
/// The switcher's panel on one monitor: a topmost window that never takes the focus, with
/// one tile per window (its icon, title and live thumbnail) and a border around the selected
/// one; with the window filter and no windows on its monitor, only a line saying so. Once a
/// key was typed in the switch, a line at the top shows the search. A normal
/// window with its DWM frame extended over it, so it's see-through (docs/research/overlay.md).
/// The tile under the mouse shows an X at the right end of its title row. A click on a tile
/// raises <see cref="TileClicked"/>, a click on its X <see cref="CloseClicked"/>.
/// </summary>
internal sealed class Overlay : Window
{
    // The panel takes at most this share of the monitor's work area, each way.
    private const double MaxShare = 0.9;

    // The hidden window's size before its first Prepare, in pixels.
    private const int ParkedSize = 100;

    // In device-independent pixels (1/96 inch), which WPF scales to the monitor.
    private const double TitleFontSize = 13;
    private const double IconSize = 16;
    private const double IconGap = 8;
    private const double SelectionThickness = 3;
    private const double TileCornerRadius = 8;
    private const double SlotCornerRadius = 4;
    private const double MessageFontSize = 15;
    private const double MessagePadding = 24;
    private const double CloseGlyphSize = 10;
    private const double CloseCornerRadius = 4;

    /// <summary>A panel's line when its monitor has no windows (the window filter).</summary>
    public const string NoWindowsText = "No windows on this monitor";

    /// <summary>A panel's line when none of its windows match the search.</summary>
    public const string NoMatchText = "No windows match";

    // The start of the search line; the typed text follows, semibold. The search looks in the
    // whole title, also the part a tile cuts off, and in the program's names (To do 15).
    private const string SearchLabel = "Search: ";

    // Where the search line cuts a long text, as WPF cuts the tiles' titles.
    private const string Ellipsis = "\u2026";

    // A panel's title, once it has its monitor; a spare's is GuiTestContract.SpareTitle.
    private const string PanelTitle = "OmniTab switcher";

    // ChromeClose, the X of Windows 11's title bars; Segoe MDL2 Assets has it too.
    private const string CloseGlyph = "";
    private static readonly FontFamily IconFont = new("Segoe Fluent Icons, Segoe MDL2 Assets");

    // Null while it's a spare.
    private MonitorInfo? _monitor;
    private readonly nint _hwnd;
    private readonly Canvas _canvas = new();
    private readonly List<Border> _tiles = [];
    private readonly List<Image> _icons = [];

    // Each tile's X, hidden unless the mouse is on its tile; hidden, it keeps its place, so
    // the title doesn't run under it.
    private readonly List<Border> _closeButtons = [];

    // The titles also tell UI Automation (the GUI test, a screen reader) which tile is which,
    // and which is selected.
    private readonly List<TextBlock> _titles = [];

    // One per tile, 0 where DWM couldn't make one.
    private readonly List<nint> _thumbnails = [];
    private PixelRect _placement;

    // The prepared panel's size in pixels; 0 x 0 before it's prepared.
    private PixelSize _panelSize;
    private PanelLook _look = new(PanelBackground.SeeThrough, light: false);
    private int _selected = -1;

    // The tile under the mouse, and the tile the left mouse button went down on; -1 for none.
    // Each with whether it's on the tile's X.
    private int _hoveredTile = -1;
    private bool _hoveredOnClose;
    private int _pressedTile = -1;
    private bool _pressedOnClose;

    // When the button went down, and when it went down for the last click on an X that
    // closed: MouseEventArgs.Timestamp, in milliseconds. For a double-click's second click.
    private int _pressedAt;
    private int? _lastClosePress;

    /// <summary>
    /// Made hidden at the primary monitor's corner, without a monitor: a spare until
    /// <see cref="MoveTo"/> gives it one. Right after a monitor is plugged in, making a window
    /// takes about 1 s (To do 13), so <see cref="Overlays"/> keeps a spare made earlier.
    /// </summary>
    /// <param name="parts">
    /// Started before it's made, so its first part has WPF's own setup too; each part's time
    /// is added, for the log: right after plugging in a monitor, making one panel took about
    /// 1 s rather than about 40 ms, nearly all of it the handle (To do 13).
    /// </param>
    public Overlay(PartTimes parts)
    {
        Title = GuiTestContract.SpareTitle;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        Background = Brushes.Transparent;
        Content = _canvas;

        // Made at the primary monitor's corner, then moved to its own monitor (MoveTo).
        Left = 0;
        Top = 0;
        parts.End("window");

        _hwnd = new WindowInteropHelper(this).EnsureHandle();
        parts.End("handle");
        SetWindowLongPtr(_hwnd, GWL_EXSTYLE, (nint)(GetWindowLongPtr(_hwnd, GWL_EXSTYLE) | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW));
        int round = DWMWCP_ROUND;
        DwmSetWindowAttribute(_hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref round, sizeof(int));

        // See-through: DWM draws the whole window as frame, and WPF leaves it uncovered
        // except for the panel's semi-transparent colour.
        HwndSource source = HwndSource.FromHwnd(_hwnd);
        source.CompositionTarget.BackgroundColor = Colors.Transparent;
        MARGINS whole = new() { cxLeftWidth = -1, cxRightWidth = -1, cyTopHeight = -1, cyBottomHeight = -1 };
        DwmExtendFrameIntoClientArea(_hwnd, ref whole);
        source.AddHook(WndProc);
        parts.End("styles and DWM");

        // On the panel, as the tile's border is under its title and thumbnail.
        _canvas.MouseLeftButtonDown += OnMouseDown;
        _canvas.MouseLeftButtonUp += OnMouseUp;
        _canvas.MouseMove += (_, e) =>
        {
            (int tile, bool onClose) = PartUnder(e);
            Hover(tile, onClose);
        };

        // A release off the panel isn't seen, so a press is forgotten when the mouse leaves.
        _canvas.MouseLeave += (_, _) =>
        {
            _pressedTile = -1;
            _pressedOnClose = false;
            Hover(-1, false);
        };
    }

    /// <summary>A tile was clicked, elsewhere than on its X: its place in the list.</summary>
    public event Action<int>? TileClicked;

    /// <summary>A tile's X was clicked: the tile's place in the list.</summary>
    public event Action<int>? CloseClicked;

    /// <summary>
    /// In the GUI test's copy: the mouse picks no tile and shows no X, so the user's real
    /// clicks can't make a test run fail; they still land on the panel, not on the window under
    /// it. The test clicks with <see cref="ClickTile"/> and hovers with <see cref="HoverTile"/>.
    /// </summary>
    public bool IgnoresMouse
    {
        get => !_canvas.IsHitTestVisible;
        init => _canvas.IsHitTestVisible = !value;
    }

    /// <summary>The prepared panel's tiles, for moving the selection by row; null when it shows none.</summary>
    public TileLayout? Layout { get; private set; }

    /// <summary>Whether the last <see cref="Prepare"/> left something to show: tiles, or the line that there are none.</summary>
    public bool IsPrepared { get; private set; }

    /// <summary>The monitor it shows on; a spare has none yet (<see cref="MoveTo"/>).</summary>
    public MonitorInfo Monitor => _monitor ?? throw new InvalidOperationException("A spare panel has no monitor yet.");

    /// <summary>
    /// Gives a spare its monitor, for as long as it lives (only its work area may change,
    /// <see cref="KeepOn"/>), with the panels' title, and moves it there, still hidden.
    /// Windows gives it that monitor's scale at once, but WPF takes it only when it's first
    /// shown (docs/research/overlay.md); FitToScale covers the difference.
    /// </summary>
    /// <param name="monitor">The monitor it shows on.</param>
    /// <param name="parts">The move's time is added, for the log.</param>
    public void MoveTo(MonitorInfo monitor, PartTimes parts)
    {
        if (_monitor != null)
        {
            throw new InvalidOperationException("A panel never changes monitor.");
        }

        _monitor = monitor;

        // The user's notification popups step under the panels by this title (CLAUDE.md).
        Title = PanelTitle;
        _placement = new PixelRect(monitor.WorkArea.X, monitor.WorkArea.Y, ParkedSize, ParkedSize);
        Place(0);
        parts.End("moved to its monitor");
    }

    /// <summary>
    /// Its monitor, read again after a display or work-area change: the same screen (<see
    /// cref="MonitorInfo.IsSameScreen"/>), perhaps with another work area, which the next
    /// <see cref="Prepare"/> centres the panel in. Nothing else needs doing: WPF handles a
    /// display change only app-wide, and Prepare and Reveal place the panel again in pixels
    /// (docs/research/overlay.md).
    /// </summary>
    public void KeepOn(MonitorInfo monitor)
    {
        if (!monitor.IsSameScreen(Monitor))
        {
            throw new ArgumentException("Another screen: a panel never changes monitor or scale.", nameof(monitor));
        }

        _monitor = monitor;
    }

    /// <summary>
    /// The scale WPF draws the window at: its monitor's, except before a new panel is first
    /// shown on a monitor at another scale than the primary's.
    /// </summary>
    public double DrawScale => VisualTreeHelper.GetDpi(this).PixelsPerDip;

    /// <summary>The size icons are read at for a monitor at this scale, in pixels.</summary>
    public static int IconPixels(double scale)
    {
        return (int)Math.Round(IconSize * scale);
    }

    /// <summary>
    /// Lays out one tile per window with its live thumbnail and places the panel, still
    /// hidden. False when there's nothing to show.
    /// </summary>
    /// <param name="windows">The windows, in the switcher's order.</param>
    /// <param name="selected">The selected window's place in the list; -1 for none.</param>
    /// <param name="emptyText">Without windows, the line to show instead (<see cref="NoWindowsText"/>, <see cref="NoMatchText"/>); null to show nothing.</param>
    /// <param name="search">The typed search, for a line at the top, also above <paramref name="emptyText"/>; null for no line.</param>
    /// <param name="look">Its background and colours.</param>
    public bool Prepare(IReadOnlyList<WindowInfo> windows, int selected, string? emptyText, string? search, PanelLook look)
    {
        ReleaseThumbnails();
        _canvas.Children.Clear();
        _tiles.Clear();
        _icons.Clear();
        _closeButtons.Clear();
        _titles.Clear();
        _selected = -1;
        _hoveredTile = -1;
        _hoveredOnClose = false;
        _pressedTile = -1;
        _pressedOnClose = false;
        _panelSize = default;
        Layout = null;
        IsPrepared = false;
        UseLook(look);

        PixelRect work = Monitor.WorkArea;
        // Made while the panel is hidden, as their sizes give the tiles their shapes: the
        // visible frame, or a minimized window's last image (docs/research/overlay.md).
        List<PixelSize> sizes = new(windows.Count);
        foreach (WindowInfo window in windows)
        {
            (nint thumbnail, PixelSize size) = MakeThumbnail(window.Handle);
            _thumbnails.Add(thumbnail);
            sizes.Add(size);
        }

        double scale = Monitor.Scale;
        PixelSize maxPanel = new((int)(work.Width * MaxShare), (int)(work.Height * MaxShare));
        TileLayout layout = TileLayout.Arrange(sizes, maxPanel, TileMetrics.ForScale(scale), searchLine: search != null);
        if (layout.Tiles.Count == 0)
        {
            if (emptyText == null)
            {
                return false;
            }

            PrepareMessage(emptyText, search);
            return true;
        }

        Layout = layout;
        if (search != null)
        {
            PixelRect line = layout.SearchLine;
            AddSearchLine(search, line.X / scale, line.Y / scale, line.Width / scale, line.Height / scale);
        }

        for (int i = 0; i < layout.Tiles.Count; i++)
        {
            AddTile(layout.Tiles[i], windows[i].Title, scale);
            ShowThumbnail(_thumbnails[i], layout.Tiles[i].Thumbnail);
        }

        PlaceCentred(layout.Panel);
        Select(selected);
        IsPrepared = true;
        return true;
    }

    /// <summary>Shows the prepared panel on top of every window, without taking the focus.</summary>
    /// <param name="icons">The windows' icons, in the list's order; null where a window has none.</param>
    public void Reveal(IReadOnlyList<ImageSource?> icons)
    {
        bool laidOutAgain = IsVisible;
        for (int i = 0; i < _icons.Count && i < icons.Count; i++)
        {
            _icons[i].Source = icons[i];
        }

        // Windows draws acrylic only on a window whose frame is active, and reads that when the
        // window shows: so the panel, which is never active, is told it is just before
        // (docs/research/overlay.md). Otherwise not, as before.
        SendMessageW(_hwnd, WM_NCACTIVATE, _look.IsBlurred ? 1 : 0, 0);
        Show();

        // In pixels, and to the top of the topmost windows, above the taskbar.
        Place(SWP_SHOWWINDOW);
        if (laidOutAgain)
        {
            HoverAtCursor();
        }
    }

    /// <summary>Hides the panel and lets go of its thumbnails.</summary>
    public void Dismiss()
    {
        // Hidden first, so the tiles don't show empty for a moment.
        Hide();
        ReleaseThumbnails();
        Hover(-1, false);
        _pressedTile = -1;
        _pressedOnClose = false;
    }

    /// <summary>
    /// For the GUI test: as a click on the tile at this place in the list, or on its X, which
    /// only a shown panel's tiles get.
    /// </summary>
    public void ClickTile(int index, bool onClose)
    {
        if (IsVisible && index >= 0 && index < _tiles.Count)
        {
            (onClose ? CloseClicked : TileClicked)?.Invoke(index);
        }
    }

    /// <summary>
    /// For the GUI test's screenshot: shows the tile at this place in the list as under the
    /// mouse, or with the mouse on its X; -1 for none.
    /// </summary>
    public void HoverTile(int index, bool onClose)
    {
        if (IsVisible && index >= -1 && index < _tiles.Count)
        {
            Hover(index, onClose);
        }
    }

    /// <summary>Moves the selection border to the tile at this place in the list.</summary>
    public void Select(int index)
    {
        int before = _selected;
        _selected = index;
        Paint(before);
        Paint(_selected);
    }

    // Only this line of text, on a panel just big enough for it; with a search, the search line
    // above it, on a panel as wide as one with tiles at least is then.
    private void PrepareMessage(string message, string? search)
    {
        TextBlock text = new() { Text = message, Foreground = _look.Text, FontSize = MessageFontSize };
        AutomationProperties.SetAutomationId(text, GuiTestContract.NoWindowsId);

        // In the canvas's units, which are the monitor's scale's.
        text.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double scale = Monitor.Scale;
        double width = text.DesiredSize.Width + (2 * MessagePadding);
        double top = MessagePadding;
        if (search != null)
        {
            TileMetrics metrics = TileMetrics.ForScale(scale);
            width = Math.Max(width, metrics.MinSearchPanelWidth / scale);
            double lineHeight = metrics.SearchLineHeight / scale;
            AddSearchLine(search, MessagePadding, top, width - (2 * MessagePadding), lineHeight);
            top += lineHeight + (metrics.Gap / scale);
        }

        Canvas.SetLeft(text, MessagePadding);
        Canvas.SetTop(text, top);
        _canvas.Children.Add(text);
        PlaceCentred(new PixelSize(
            (int)Math.Ceiling(width * scale),
            (int)Math.Ceiling((top + text.DesiredSize.Height + MessagePadding) * scale)));
        IsPrepared = true;
    }

    // "Search: " and the typed text, in device-independent pixels: from this left edge,
    // at most this wide, centred in this height. A text too long for it is cut at its start, so
    // what was typed last shows.
    private void AddSearchLine(string search, double left, double top, double width, double height)
    {
        TextBlock line = new() { Foreground = _look.Text, FontSize = MessageFontSize };
        AutomationProperties.SetAutomationId(line, GuiTestContract.SearchLineId);

        // A character at a time: a search is a few dozen characters at most, typed by hand.
        string shown = search;
        bool cut = false;
        while (true)
        {
            line.Inlines.Clear();
            line.Inlines.Add(new Run(SearchLabel));
            line.Inlines.Add(new Run(cut ? Ellipsis + shown : shown) { FontWeight = FontWeights.SemiBold });
            line.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            if (line.DesiredSize.Width <= width || shown.Length == 0)
            {
                break;
            }

            shown = shown[1..];
            cut = true;
        }

        Canvas.SetLeft(line, left);
        Canvas.SetTop(line, top + ((height - line.DesiredSize.Height) / 2));
        _canvas.Children.Add(line);
    }

    // Sizes the canvas and the window for a panel of this size in pixels, and places it in the
    // middle of the work area; a panel larger than that (hundreds of windows) starts at its top-left.
    private void PlaceCentred(PixelSize panel)
    {
        PixelRect work = Monitor.WorkArea;
        _panelSize = panel;
        _canvas.Width = panel.Width / Monitor.Scale;
        _canvas.Height = panel.Height / Monitor.Scale;
        FitToScale(DrawScale);
        _placement = new PixelRect(
            work.X + Math.Max(0, (work.Width - panel.Width) / 2),
            work.Y + Math.Max(0, (work.Height - panel.Height) / 2),
            panel.Width,
            panel.Height);
        Place(0);
    }

    // The panel's colour, and for a blurred background Windows' acrylic, dark or light, which
    // Reveal makes show.
    private void UseLook(PanelLook look)
    {
        _look = look;
        _canvas.Background = look.Panel;
        // Otherwise auto, as before the setting: what a window has until it's set.
        int backdrop = look.IsBlurred ? DWMSBT_TRANSIENTWINDOW : DWMSBT_AUTO;
        DwmSetWindowAttribute(_hwnd, DWMWA_SYSTEMBACKDROP_TYPE, ref backdrop, sizeof(int));

        // Dark mode tints the acrylic dark. Only then: it also darkens DWM's 1 px border, which
        // the other backgrounds keep light grey, as before.
        int dark = look.IsBlurred && !look.IsLight ? 1 : 0;
        DwmSetWindowAttribute(_hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));
    }

    private static void PlaceOnCanvas(FrameworkElement element, PixelRect rect, double scale)
    {
        Canvas.SetLeft(element, rect.X / scale);
        Canvas.SetTop(element, rect.Y / scale);
        element.Width = rect.Width / scale;
        element.Height = rect.Height / scale;
    }

    // The thumbnail and its source's size; 0 and 0 x 0 when DWM can't make one, e.g. as the
    // window just closed.
    private (nint Thumbnail, PixelSize Size) MakeThumbnail(nint window)
    {
        if (DwmRegisterThumbnail(_hwnd, window, out nint thumbnail) != 0)
        {
            return (0, default);
        }

        if (DwmQueryThumbnailSourceSize(thumbnail, out SIZE size) != 0)
        {
            DwmUnregisterThumbnail(thumbnail);
            return (0, default);
        }

        return (thumbnail, new PixelSize(size.cx, size.cy));
    }

    // In the overlay's client area, which is the whole window, in pixels. DWM draws the
    // thumbnail on top of the overlay's own content.
    private static void ShowThumbnail(nint thumbnail, PixelRect rect)
    {
        if (thumbnail == 0)
        {
            return;
        }

        DWM_THUMBNAIL_PROPERTIES properties = new()
        {
            dwFlags = DWM_TNP_RECTDESTINATION | DWM_TNP_OPACITY | DWM_TNP_VISIBLE | DWM_TNP_SOURCECLIENTAREAONLY,
            rcDestination = new RECT { Left = rect.X, Top = rect.Y, Right = rect.Right, Bottom = rect.Bottom },
            opacity = 255,
            fVisible = 1,

            // The whole window with its title bar, as in Windows' switcher.
            fSourceClientAreaOnly = 0,
        };
        DwmUpdateThumbnailProperties(thumbnail, ref properties);
    }

    private void ReleaseThumbnails()
    {
        foreach (nint thumbnail in _thumbnails)
        {
            if (thumbnail != 0)
            {
                DwmUnregisterThumbnail(thumbnail);
            }
        }

        _thumbnails.Clear();
    }

    // WPF draws at the scale Windows gave the window. The canvas is laid out at the
    // monitor's scale, and stretched by the difference if the two differ, so the panel
    // has the layout's size in pixels either way. The window's size follows.
    private void FitToScale(double drawScale)
    {
        // A spare is never shown, so WPF keeps its scale; this is only in case.
        if (_monitor is not MonitorInfo monitor)
        {
            return;
        }

        double stretch = monitor.Scale / drawScale;
        _canvas.LayoutTransform = stretch == 1 ? Transform.Identity : new ScaleTransform(stretch, stretch);
        if (_panelSize.Width > 0)
        {
            Width = _panelSize.Width / drawScale;
            Height = _panelSize.Height / drawScale;
        }
    }

    // WPF took a new scale: at the first showing on a monitor at another scale than the
    // primary's. WPF also resizes the window for it, so it's placed again after.
    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        FitToScale(newDpi.PixelsPerDip);
        Dispatcher.InvokeAsync(() => Place(0));
    }

    private void Place(uint flags)
    {
        SetWindowPos(_hwnd, HWND_TOPMOST, _placement.X, _placement.Y, _placement.Width, _placement.Height, SWP_NOACTIVATE | flags);
    }

    private void AddTile(Tile tile, string title, double scale)
    {
        // The border is drawn in the tile's inset, never over the thumbnail, which DWM
        // draws on top of everything (docs/research/overlay.md).
        Border border = new()
        {
            BorderThickness = new Thickness(SelectionThickness),
            BorderBrush = Brushes.Transparent,
            Background = Brushes.Transparent,
            CornerRadius = new CornerRadius(TileCornerRadius),
        };
        PlaceOnCanvas(border, tile.Bounds, scale);
        _canvas.Children.Add(border);
        _tiles.Add(border);

        // The icon's place is kept when it has none, so the titles line up.
        Image icon = new()
        {
            Width = IconSize,
            Height = IconSize,
            Margin = new Thickness(0, 0, IconGap, 0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        RenderOptions.SetBitmapScalingMode(icon, BitmapScalingMode.HighQuality);
        DockPanel.SetDock(icon, Dock.Left);
        _icons.Add(icon);

        TextBlock text = new()
        {
            Text = title,
            Foreground = _look.Text,
            FontSize = TitleFontSize,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        };
        AutomationProperties.SetAutomationId(text, GuiTestContract.TileId(_titles.Count));
        _titles.Add(text);

        // At the layout's place for it, which is where a click closes: docked first, so it keeps
        // its width on a tile too narrow for the icon as well. Its colours are Paint's.
        Border close = new()
        {
            Width = tile.CloseButton.Width / scale,
            CornerRadius = new CornerRadius(CloseCornerRadius),
            Visibility = Visibility.Hidden,
            Child = new TextBlock
            {
                Text = CloseGlyph,
                FontFamily = IconFont,
                FontSize = CloseGlyphSize,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            },
        };
        DockPanel.SetDock(close, Dock.Right);
        _closeButtons.Add(close);

        DockPanel titleRow = new();
        titleRow.Children.Add(close);
        titleRow.Children.Add(icon);
        titleRow.Children.Add(text);
        PlaceOnCanvas(titleRow, tile.Title, scale);
        _canvas.Children.Add(titleRow);

        // Under the live thumbnail: shows where DWM couldn't make one, or the window has
        // see-through parts.
        Rectangle shape = new() { Fill = _look.Slot, RadiusX = SlotCornerRadius, RadiusY = SlotCornerRadius };
        PlaceOnCanvas(shape, tile.Thumbnail, scale);
        _canvas.Children.Add(shape);
    }

    // A click is a press and a release on the same tile, both on its X or both elsewhere on it;
    // one on each does nothing. It acts at the release: at the press, the window coming to the
    // front would get the release without its press.
    private void OnMouseDown(object sender, MouseButtonEventArgs e)
    {
        (_pressedTile, _pressedOnClose) = PartUnder(e);
        _pressedAt = e.Timestamp;

        // So the X shows when the mouse hasn't moved since the tiles were laid out.
        Hover(_pressedTile, _pressedOnClose);
    }

    private void OnMouseUp(object sender, MouseButtonEventArgs e)
    {
        (int tile, bool onClose) = PartUnder(e);
        bool clicked = tile >= 0 && tile == _pressedTile && onClose == _pressedOnClose;
        _pressedTile = -1;
        if (!clicked)
        {
            return;
        }

        if (!onClose)
        {
            TileClicked?.Invoke(tile);
        }
        else if (_lastClosePress is int last && unchecked(_pressedAt - last) < (int)GetDoubleClickTime())
        {
            // By then the first click's window may have closed, and the next tile's X be under
            // the mouse (HoverAtCursor): a double-click closes one window, not two.
            Console.WriteLine("Click on X: a double-click's second click, ignored.");
        }
        else
        {
            _lastClosePress = _pressedAt;
            CloseClicked?.Invoke(tile);
        }
    }

    // A lighter background and the X under the mouse, the X red with the mouse on it; the
    // selection doesn't move.
    private void Hover(int index, bool onClose)
    {
        onClose = index >= 0 && onClose;
        if (index == _hoveredTile && onClose == _hoveredOnClose)
        {
            return;
        }

        int before = _hoveredTile;
        _hoveredTile = index;
        _hoveredOnClose = onClose;
        Paint(before);
        Paint(_hoveredTile);
    }

    // Laid out again while it shows, under a mouse that may not move: after a close, the next
    // tile may have taken the closed one's place, and its X shows at once, as a click there
    // closes it. Not in the test copy, where the user's mouse shows nothing.
    private void HoverAtCursor()
    {
        if (!IgnoresMouse && GetCursorPos(out POINT cursor))
        {
            (int tile, bool onClose) = PartAt(cursor.X - _placement.X, cursor.Y - _placement.Y);
            Hover(tile, onClose);
        }
    }

    // The selected tile has the accent border and the lightest background; the selection
    // wins over the mouse.
    private void Paint(int index)
    {
        if (index < 0 || index >= _tiles.Count)
        {
            return;
        }

        bool selected = index == _selected;
        bool hovered = index == _hoveredTile;
        _tiles[index].BorderBrush = selected ? _look.Selection : Brushes.Transparent;
        _tiles[index].Background = selected ? _look.SelectedTile
            : hovered ? _look.HoveredTile
            : Brushes.Transparent;
        AutomationProperties.SetItemStatus(_titles[index], selected ? GuiTestContract.SelectedStatus : "");

        bool onClose = hovered && _hoveredOnClose;
        Border close = _closeButtons[index];
        close.Visibility = hovered ? Visibility.Visible : Visibility.Hidden;
        close.Background = onClose ? _look.CloseHovered : Brushes.Transparent;
        TextElement.SetForeground(close, onClose ? _look.CloseHoveredText : _look.Text);
    }

    // The canvas is laid out at the monitor's scale, so its points times that scale are the
    // layout's pixels.
    private (int Tile, bool OnClose) PartUnder(MouseEventArgs e)
    {
        Point point = e.GetPosition(_canvas);
        return PartAt((int)(point.X * Monitor.Scale), (int)(point.Y * Monitor.Scale));
    }

    // The tile at this point of the panel, in the layout's pixels, and whether it's on its X.
    private (int Tile, bool OnClose) PartAt(int x, int y)
    {
        int tile = Layout?.TileAt(x, y) ?? -1;
        return (tile, Layout?.IsOnCloseButton(tile, x, y) == true);
    }

    private nint WndProc(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
    {
        // A click on the panel must not take the focus from the window in front.
        if (msg == WM_MOUSEACTIVATE)
        {
            handled = true;
            return MA_NOACTIVATE;
        }

        return 0;
    }
}
