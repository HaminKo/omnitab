using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using OmniTab.Core;
using static OmniTab.NativeMethods;

namespace OmniTab;

/// <summary>
/// The switcher's panel on the primary monitor: a topmost window that never takes the
/// focus, with one tile per window (its icon, title and live thumbnail) and a border around
/// the selected one. A normal window with its DWM frame extended over it, so it's
/// see-through (docs/research/overlay.md). A click on a tile raises <see cref="TileClicked"/>.
/// </summary>
internal sealed class Overlay : Window
{
    // The panel takes at most this share of the monitor's work area, each way.
    private const double MaxShare = 0.9;

    // In device-independent pixels (1/96 inch), which WPF scales to the monitor.
    private const double TitleFontSize = 13;
    private const double IconSize = 16;
    private const double IconGap = 8;
    private const double SelectionThickness = 3;
    private const double TileCornerRadius = 8;
    private const double SlotCornerRadius = 4;

    // 90 %: at 80 % the text of the window behind showed through clearly enough to distract.
    private static readonly Brush PanelBrush = Frozen(Color.FromArgb(0xE6, 0x20, 0x20, 0x20));
    private static readonly Brush SelectedTileBrush = Frozen(Color.FromArgb(0x18, 0xFF, 0xFF, 0xFF));
    private static readonly Brush HoveredTileBrush = Frozen(Color.FromArgb(0x10, 0xFF, 0xFF, 0xFF));
    private static readonly Brush SlotBrush = Frozen(Color.FromArgb(0x30, 0xFF, 0xFF, 0xFF));

    private readonly nint _hwnd;
    private readonly Canvas _canvas = new() { Background = PanelBrush };
    private readonly List<Border> _tiles = [];
    private readonly List<Image> _icons = [];

    // The titles also tell UI Automation (the GUI test, a screen reader) which tile is which,
    // and which is selected.
    private readonly List<TextBlock> _titles = [];

    // One per tile, 0 where DWM couldn't make one.
    private readonly List<nint> _thumbnails = [];
    private IReadOnlyList<WindowInfo> _windows = [];
    private PixelRect _placement;
    private double _scale = 1;
    private Brush _selectionBrush = Brushes.White;
    private int _selected = -1;

    // The tile under the mouse, and the tile the left mouse button went down on; -1 for none.
    private int _hoveredTile = -1;
    private int _pressedTile = -1;

    public Overlay()
    {
        Title = "OmniTab switcher";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        Background = Brushes.Transparent;
        Content = _canvas;

        // Made on the primary monitor, so its scale doesn't change when it's placed there.
        Left = 0;
        Top = 0;

        _hwnd = new WindowInteropHelper(this).EnsureHandle();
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

        // On the panel, as the tile's border is under its title and thumbnail.
        _canvas.MouseLeftButtonDown += OnMouseDown;
        _canvas.MouseLeftButtonUp += OnMouseUp;
        _canvas.MouseMove += (_, e) => Hover(TileUnder(e));

        // A release off the panel isn't seen, so a press is forgotten when the mouse leaves.
        _canvas.MouseLeave += (_, _) =>
        {
            _pressedTile = -1;
            Hover(-1);
        };
    }

    /// <summary>A tile was clicked: its place in the list.</summary>
    public event Action<int>? TileClicked;

    /// <summary>
    /// In the GUI test's copy: the mouse picks no tile, so the user's real clicks can't make a
    /// test run fail; they still land on the panel, not on the window under it. The test
    /// clicks with <see cref="ClickTile"/>.
    /// </summary>
    public bool IgnoresMouse
    {
        get => !_canvas.IsHitTestVisible;
        init => _canvas.IsHitTestVisible = !value;
    }

    /// <summary>The prepared panel's tiles, for moving the selection by row; null when there's no panel.</summary>
    public TileLayout? Layout { get; private set; }

    /// <summary>
    /// Lays out one tile per window with its live thumbnail and places the panel, still
    /// hidden. False when there's nothing to show.
    /// </summary>
    /// <param name="windows">The windows, in the switcher's order.</param>
    /// <param name="selected">The selected window's place in the list.</param>
    public bool Prepare(IReadOnlyList<WindowInfo> windows, int selected)
    {
        ReleaseThumbnails();
        _canvas.Children.Clear();
        _tiles.Clear();
        _icons.Clear();
        _titles.Clear();
        _selected = -1;
        _hoveredTile = -1;
        _pressedTile = -1;
        _windows = windows;
        Layout = null;

        // Without the monitor, no switcher on screen; Alt+Tab still switches.
        if (PrimaryWorkArea() is not PixelRect work)
        {
            return false;
        }

        // Made while the panel is hidden, as their sizes give the tiles their shapes: the
        // visible frame, or a minimized window's last image (docs/research/overlay.md).
        List<PixelSize> sizes = new(windows.Count);
        foreach (WindowInfo window in windows)
        {
            (nint thumbnail, PixelSize size) = MakeThumbnail(window.Handle);
            _thumbnails.Add(thumbnail);
            sizes.Add(size);
        }

        double scale = GetDpiForWindow(_hwnd) / 96.0;
        PixelSize maxPanel = new((int)(work.Width * MaxShare), (int)(work.Height * MaxShare));
        TileLayout layout = TileLayout.Arrange(sizes, maxPanel, TileMetrics.ForScale(scale));
        if (layout.Tiles.Count == 0)
        {
            return false;
        }

        Layout = layout;
        _scale = scale;

        // Read each time, so a changed accent colour shows at the next Alt+Tab.
        _selectionBrush = Frozen(SystemColors.AccentColorLight2);
        for (int i = 0; i < layout.Tiles.Count; i++)
        {
            AddTile(layout.Tiles[i], windows[i].Title, scale);
            ShowThumbnail(_thumbnails[i], layout.Tiles[i].Thumbnail);
        }

        _canvas.Width = layout.Panel.Width / scale;
        _canvas.Height = layout.Panel.Height / scale;
        Width = _canvas.Width;
        Height = _canvas.Height;
        // Centred; a panel larger than the work area (hundreds of windows) starts at its top-left.
        _placement = new PixelRect(
            work.X + Math.Max(0, (work.Width - layout.Panel.Width) / 2),
            work.Y + Math.Max(0, (work.Height - layout.Panel.Height) / 2),
            layout.Panel.Width,
            layout.Panel.Height);
        Place(0);
        Select(selected);
        return true;
    }

    /// <summary>
    /// Reads the windows' icons and shows the prepared panel on top of every window, without
    /// taking the focus. The icons wait until now, so a quick Alt+Tab doesn't read them.
    /// </summary>
    public void Reveal()
    {
        int iconPixels = (int)Math.Round(IconSize * GetDpiForWindow(_hwnd) / 96.0);
        HashSet<uint> slowThreads = [];
        for (int i = 0; i < _icons.Count; i++)
        {
            _icons[i].Source = IconReader.Read(_windows[i].Handle, iconPixels, slowThreads);
        }

        Show();

        // In pixels, and to the top of the topmost windows, above the taskbar.
        Place(SWP_SHOWWINDOW);
    }

    /// <summary>Hides the panel and lets go of its thumbnails.</summary>
    public void Dismiss()
    {
        // Hidden first, so the tiles don't show empty for a moment.
        Hide();
        ReleaseThumbnails();
        _hoveredTile = -1;
        _pressedTile = -1;
    }

    /// <summary>
    /// For the GUI test: as a click on the tile at this place in the list, which only a
    /// shown panel's tiles get.
    /// </summary>
    public void ClickTile(int index)
    {
        if (IsVisible && index >= 0 && index < _tiles.Count)
        {
            TileClicked?.Invoke(index);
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

    private static Brush Frozen(Color color)
    {
        SolidColorBrush brush = new(color);
        brush.Freeze();
        return brush;
    }

    private static PixelRect? PrimaryWorkArea()
    {
        MONITORINFO info = new() { cbSize = Marshal.SizeOf<MONITORINFO>() };
        if (!GetMonitorInfoW(MonitorFromPoint(new POINT(), MONITOR_DEFAULTTOPRIMARY), ref info))
        {
            return null;
        }

        RECT work = info.rcWork;
        return new PixelRect(work.Left, work.Top, work.Right - work.Left, work.Bottom - work.Top);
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
            Foreground = Brushes.White,
            FontSize = TitleFontSize,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        };
        AutomationProperties.SetAutomationId(text, GuiTestContract.TileId(_titles.Count));
        _titles.Add(text);
        DockPanel titleRow = new();
        titleRow.Children.Add(icon);
        titleRow.Children.Add(text);
        PlaceOnCanvas(titleRow, tile.Title, scale);
        _canvas.Children.Add(titleRow);

        // Under the live thumbnail: shows where DWM couldn't make one, or the window has
        // see-through parts.
        Rectangle shape = new() { Fill = SlotBrush, RadiusX = SlotCornerRadius, RadiusY = SlotCornerRadius };
        PlaceOnCanvas(shape, tile.Thumbnail, scale);
        _canvas.Children.Add(shape);
    }

    // A click is a press and a release on the same tile. It switches at the release: at the
    // press, the window coming to the front would get the release without its press.
    private void OnMouseDown(object sender, MouseButtonEventArgs e)
    {
        _pressedTile = TileUnder(e);
    }

    private void OnMouseUp(object sender, MouseButtonEventArgs e)
    {
        int tile = TileUnder(e);
        bool clicked = tile >= 0 && tile == _pressedTile;
        _pressedTile = -1;
        if (clicked)
        {
            TileClicked?.Invoke(tile);
        }
    }

    // A lighter background under the mouse; the selection doesn't move.
    private void Hover(int index)
    {
        if (index == _hoveredTile)
        {
            return;
        }

        int before = _hoveredTile;
        _hoveredTile = index;
        Paint(before);
        Paint(_hoveredTile);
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
        _tiles[index].BorderBrush = selected ? _selectionBrush : Brushes.Transparent;
        _tiles[index].Background = selected ? SelectedTileBrush
            : index == _hoveredTile ? HoveredTileBrush
            : Brushes.Transparent;
        AutomationProperties.SetItemStatus(_titles[index], selected ? GuiTestContract.SelectedStatus : "");
    }

    // The panel fills the window, so its points times the scale are the layout's pixels.
    private int TileUnder(MouseEventArgs e)
    {
        Point point = e.GetPosition(_canvas);
        return Layout?.TileAt((int)(point.X * _scale), (int)(point.Y * _scale)) ?? -1;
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
