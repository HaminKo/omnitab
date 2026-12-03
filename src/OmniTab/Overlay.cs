using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using OmniTab.Core;
using static OmniTab.NativeMethods;

namespace OmniTab;

/// <summary>
/// The switcher's panel on the primary monitor: a topmost window that never takes the
/// focus, with one tile per window and a border around the selected one. A normal window
/// with its DWM frame extended over it, so it's see-through (docs/research/overlay.md).
/// </summary>
internal sealed class Overlay : Window
{
    // The panel takes at most this share of the monitor's work area, each way.
    private const double MaxShare = 0.9;

    // In device-independent pixels (1/96 inch), which WPF scales to the monitor.
    private const double TitleFontSize = 13;
    private const double SelectionThickness = 3;
    private const double TileCornerRadius = 8;
    private const double SlotCornerRadius = 4;

    // 90 %: at 80 % the text of the window behind showed through clearly enough to distract.
    private static readonly Brush PanelBrush = Frozen(Color.FromArgb(0xE6, 0x20, 0x20, 0x20));
    private static readonly Brush SelectedTileBrush = Frozen(Color.FromArgb(0x18, 0xFF, 0xFF, 0xFF));
    private static readonly Brush SlotBrush = Frozen(Color.FromArgb(0x30, 0xFF, 0xFF, 0xFF));

    private readonly nint _hwnd;
    private readonly Canvas _canvas = new() { Background = PanelBrush };
    private readonly List<Border> _tiles = [];
    private PixelRect _placement;
    private Brush _selectionBrush = Brushes.White;
    private int _selected = -1;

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
    }

    /// <summary>
    /// Lays out one tile per window and places the panel, still hidden. False when there's
    /// nothing to show.
    /// </summary>
    /// <param name="titles">The windows' titles, in the switcher's order.</param>
    /// <param name="sizes">The windows' sizes, in the same order.</param>
    /// <param name="selected">The selected window's place in the list.</param>
    public bool Prepare(IReadOnlyList<string> titles, IReadOnlyList<PixelSize> sizes, int selected)
    {
        _canvas.Children.Clear();
        _tiles.Clear();
        _selected = -1;

        // Without the monitor, no switcher on screen; Alt+Tab still switches.
        if (PrimaryWorkArea() is not PixelRect work)
        {
            return false;
        }

        double scale = GetDpiForWindow(_hwnd) / 96.0;
        PixelSize maxPanel = new((int)(work.Width * MaxShare), (int)(work.Height * MaxShare));
        TileLayout layout = TileLayout.Arrange(sizes, maxPanel, TileMetrics.ForScale(scale));
        if (layout.Tiles.Count == 0)
        {
            return false;
        }

        // Read each time, so a changed accent colour shows at the next Alt+Tab.
        _selectionBrush = Frozen(SystemColors.AccentColorLight2);
        for (int i = 0; i < layout.Tiles.Count; i++)
        {
            AddTile(layout.Tiles[i], titles[i], scale);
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

    /// <summary>Shows the prepared panel on top of every window, without taking the focus.</summary>
    public void Reveal()
    {
        Show();

        // In pixels, and to the top of the topmost windows, above the taskbar.
        Place(SWP_SHOWWINDOW);
    }

    /// <summary>Moves the selection border to the tile at this place in the list.</summary>
    public void Select(int index)
    {
        if (_selected >= 0 && _selected < _tiles.Count)
        {
            _tiles[_selected].BorderBrush = Brushes.Transparent;
            _tiles[_selected].Background = Brushes.Transparent;
        }

        _selected = index;
        if (_selected >= 0 && _selected < _tiles.Count)
        {
            _tiles[_selected].BorderBrush = _selectionBrush;
            _tiles[_selected].Background = SelectedTileBrush;
        }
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

        TextBlock text = new()
        {
            Text = title,
            Foreground = Brushes.White,
            FontSize = TitleFontSize,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Border titleRow = new() { Child = text };
        PlaceOnCanvas(titleRow, tile.Title, scale);
        _canvas.Children.Add(titleRow);

        // Where step C puts the live thumbnail; until then, the window's shape.
        Rectangle shape = new() { Fill = SlotBrush, RadiusX = SlotCornerRadius, RadiusY = SlotCornerRadius };
        PlaceOnCanvas(shape, tile.Thumbnail, scale);
        _canvas.Children.Add(shape);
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
