using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using OmniTab.Core;
using static OmniTab.NativeMethods;

namespace OmniTab;

/// <summary>The tray menu's items, also as the GUI test names them (<see cref="GuiTestContract.MenuMessage"/>).</summary>
public enum TrayMenuItem
{
    Settings,
    EveryMonitor,
    ActiveMonitorOnly,
    MouseMonitor,
    FrontWindowMonitor,
    OnlyWindowsOnThisMonitor,
    BackgroundSeeThrough,
    BackgroundBlurred,
    BackgroundSolid,
    ColoursFollowWindows,
    ColoursDark,
    ColoursLight,
    StartWithWindows,
    Pause,
    Exit,
}

/// <summary>
/// OmniTab's menu: opened by a click on the tray icon in the user's copy, and by the GUI test
/// in the test copy, which has no icon; the test also clicks its items with a message. A WPF
/// menu in Windows 11's look (TrayMenu.xaml), dark or light as the Look submenu's Colours
/// say. Each setting is one click; the ticks show the settings as they are, Start with Windows
/// as Windows has it when the menu opens. "Settings..." opens the settings window, which has
/// the same settings with a line on each.
/// </summary>
internal sealed class TrayMenu
{
    // Windows 11's menu colours, as WPF's own Windows 11 style has them; the highlight as
    // Windows 11's (WinUI's) menus, a little stronger than WPF's (docs/research/tray-menu.md).
    private static readonly MenuColours DarkColours = new(
        Background: Color.FromRgb(0x2C, 0x2C, 0x2C),
        Border: Color.FromArgb(0x33, 0x00, 0x00, 0x00),
        Text: Colors.White,
        DisabledText: Color.FromArgb(0x5D, 0xFF, 0xFF, 0xFF),
        Highlight: Color.FromArgb(0x0F, 0xFF, 0xFF, 0xFF),
        Separator: Color.FromArgb(0x15, 0xFF, 0xFF, 0xFF));

    private static readonly MenuColours LightColours = new(
        Background: Color.FromRgb(0xF9, 0xF9, 0xF9),
        Border: Color.FromArgb(0x0F, 0x00, 0x00, 0x00),
        Text: Color.FromArgb(0xE4, 0x00, 0x00, 0x00),
        DisabledText: Color.FromArgb(0x5C, 0x00, 0x00, 0x00),
        Highlight: Color.FromArgb(0x09, 0x00, 0x00, 0x00),
        Separator: Color.FromArgb(0x0F, 0x00, 0x00, 0x00));

    private readonly ContextMenu _menu = new();
    private readonly Dictionary<TrayMenuItem, MenuItem> _items = [];
    private readonly Func<Settings> _settings;
    private readonly Func<bool> _startsWithWindows;
    private readonly Func<bool> _paused;
    private bool _takeFront;

    /// <param name="openSettings">Opens the settings window, or brings it to the front.</param>
    /// <param name="settings">The settings in use.</param>
    /// <param name="changeSettings">Uses and saves these settings.</param>
    /// <param name="startsWithWindows">Whether Windows starts this copy at sign-in, read from the registry.</param>
    /// <param name="setStartWithWindows">Turns Start with Windows on or off.</param>
    /// <param name="paused">Whether OmniTab is paused.</param>
    /// <param name="setPaused">Pauses OmniTab, or goes on.</param>
    /// <param name="exit">Ends OmniTab.</param>
    public TrayMenu(
        Action openSettings,
        Func<Settings> settings,
        Action<Settings> changeSettings,
        Func<bool> startsWithWindows,
        Action<bool> setStartWithWindows,
        Func<bool> paused,
        Action<bool> setPaused,
        Action exit)
    {
        _settings = settings;
        _startsWithWindows = startsWithWindows;
        _paused = paused;
        void Change(Func<Settings, Settings> change) => changeSettings(change(_settings()));

        _menu.Resources = new ResourceDictionary { Source = new Uri("/OmniTab;component/TrayMenu.xaml", UriKind.Relative) };

        // Set here rather than found by WPF, so it's measured in it before it first opens.
        _menu.Style = (Style)_menu.Resources[typeof(ContextMenu)];
        ItemCollection items = _menu.Items;

        // Closed first, so the window takes the front from it.
        Add(items, TrayMenuItem.Settings, "Settings...", () =>
        {
            _menu.IsOpen = false;
            openSettings();
        });
        items.Add(new Separator());
        AddHeading(items, "Show the switcher on");
        Add(items, TrayMenuItem.EveryMonitor, "Every monitor", () => Change(s => s with { Monitors = MonitorMode.All }));
        Add(items, TrayMenuItem.ActiveMonitorOnly, "The active monitor only", () => Change(s => s with { Monitors = MonitorMode.Active }));
        items.Add(new Separator());
        AddHeading(items, "Active monitor");
        Add(items, TrayMenuItem.MouseMonitor, "The mouse's monitor", () => Change(s => s with { ActiveMonitor = ActiveMonitorMode.Cursor }));
        Add(items, TrayMenuItem.FrontWindowMonitor, "The front window's monitor", () => Change(s => s with { ActiveMonitor = ActiveMonitorMode.Foreground }));
        items.Add(new Separator());
        Add(
            items,
            TrayMenuItem.OnlyWindowsOnThisMonitor,
            "Each monitor shows only its own windows",
            () => Change(s => s with { OnlyWindowsOnThisMonitor = !s.OnlyWindowsOnThisMonitor }));

        // Set once and rarely changed, so in a submenu (docs/decisions.md).
        MenuItem look = new() { Header = "Look" };
        items.Add(look);
        ItemCollection lookItems = look.Items;
        AddHeading(lookItems, "Background");
        Add(lookItems, TrayMenuItem.BackgroundSeeThrough, "See-through", () => Change(s => s with { Background = PanelBackground.SeeThrough }));
        Add(lookItems, TrayMenuItem.BackgroundBlurred, "Blurred", () => Change(s => s with { Background = PanelBackground.Blurred }));
        Add(lookItems, TrayMenuItem.BackgroundSolid, "Solid", () => Change(s => s with { Background = PanelBackground.Solid }));
        lookItems.Add(new Separator());
        AddHeading(lookItems, "Colours");
        Add(lookItems, TrayMenuItem.ColoursFollowWindows, "Follow Windows", () => Change(s => s with { Colours = PanelColours.FollowWindows }));
        Add(lookItems, TrayMenuItem.ColoursDark, "Dark", () => Change(s => s with { Colours = PanelColours.Dark }));
        Add(lookItems, TrayMenuItem.ColoursLight, "Light", () => Change(s => s with { Colours = PanelColours.Light }));
        items.Add(new Separator());

        // Read again at the click: Task Manager may have turned it off since the menu opened.
        Add(items, TrayMenuItem.StartWithWindows, "Start with Windows", () => setStartWithWindows(!startsWithWindows()));
        Add(items, TrayMenuItem.Pause, "Pause OmniTab", () => setPaused(!paused()));
        items.Add(new Separator());
        Add(items, TrayMenuItem.Exit, "Exit", () =>
        {
            _menu.IsOpen = false;
            exit();
        });

        _menu.Opened += (_, _) => OnOpened();
    }

    /// <summary>
    /// Opens the menu at the mouse (<see cref="Open"/>), and gives it the front, so the keys
    /// reach it and a click elsewhere closes it. For a click on the tray icon, which lets
    /// OmniTab take the front.
    /// </summary>
    public void OpenAtMouse()
    {
        Open(System.Windows.Forms.Cursor.Position, takeFront: true);
    }

    /// <summary>
    /// Opens the menu at this point on the primary monitor, in pixels (<see cref="Open"/>), and
    /// the Look submenu too if asked, without taking the front: for the GUI test.
    /// </summary>
    public void OpenAt(int x, int y, bool withLook)
    {
        Open(new System.Drawing.Point(x, y), takeFront: false);
        foreach (object item in _menu.Items)
        {
            if (item is MenuItem { HasItems: true } submenu)
            {
                submenu.IsSubmenuOpen = withLook;
            }
        }
    }

    public void Close()
    {
        _menu.IsOpen = false;
    }

    /// <summary>Clicks this item, as the mouse would on the open menu.</summary>
    public void Click(TrayMenuItem item)
    {
        _items[item].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
    }

    // Opens the menu with its box's corner at this point, in pixels, as Windows places its
    // menus: right of and below the point where the work area of the point's monitor has room,
    // else left of or above it. Its window, with the room for the shadow, stays inside the
    // work area, as WPF would otherwise move it: above the taskbar, for a click on the tray.
    private void Open(System.Drawing.Point at, bool takeFront)
    {
        ShowSettings();
        _menu.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        Size window = _menu.DesiredSize;
        Thickness room = (Thickness)_menu.Resources["TrayMenu.ShadowRoom"];
        double boxWidth = window.Width - room.Left - room.Right;
        double boxHeight = window.Height - room.Top - room.Bottom;

        // In WPF's units at the primary monitor's scale, in which it places the menu (measured:
        // docs/research/tray-menu.md).
        double scale = GetDpiForSystem() / 96.0;
        System.Drawing.Rectangle area = System.Windows.Forms.Screen.FromPoint(at).WorkingArea;
        double x = at.X / scale;
        double y = at.Y / scale;
        double left = x + boxWidth + room.Right <= area.Right / scale ? x - room.Left : x - boxWidth - room.Left;
        double top = y + boxHeight + room.Bottom <= area.Bottom / scale
            ? y - room.Top
            : Math.Min(y - boxHeight - room.Top, (area.Bottom / scale) - window.Height);
        _menu.Placement = PlacementMode.AbsolutePoint;
        _menu.HorizontalOffset = Math.Max(Math.Min(left, (area.Right / scale) - window.Width), area.Left / scale);
        _menu.VerticalOffset = Math.Max(top, area.Top / scale);
        _takeFront = takeFront;
        _menu.IsOpen = true;
    }

    private void OnOpened()
    {
        // The menu's own window only exists now.
        if (_takeFront && PresentationSource.FromVisual(_menu) is HwndSource source)
        {
            SetForegroundWindow(source.Handle);
        }
    }

    // The ticks, the colours, and the active monitor's items greyed out while every monitor
    // has a panel. Start with Windows as the registry has it now.
    private void ShowSettings()
    {
        Settings settings = _settings();
        bool activeOnly = settings.Monitors == MonitorMode.Active;
        _items[TrayMenuItem.EveryMonitor].IsChecked = !activeOnly;
        _items[TrayMenuItem.ActiveMonitorOnly].IsChecked = activeOnly;
        _items[TrayMenuItem.MouseMonitor].IsChecked = settings.ActiveMonitor == ActiveMonitorMode.Cursor;
        _items[TrayMenuItem.FrontWindowMonitor].IsChecked = settings.ActiveMonitor == ActiveMonitorMode.Foreground;
        _items[TrayMenuItem.MouseMonitor].IsEnabled = activeOnly;
        _items[TrayMenuItem.FrontWindowMonitor].IsEnabled = activeOnly;
        _items[TrayMenuItem.OnlyWindowsOnThisMonitor].IsChecked = settings.OnlyWindowsOnThisMonitor;
        _items[TrayMenuItem.BackgroundSeeThrough].IsChecked = settings.Background == PanelBackground.SeeThrough;
        _items[TrayMenuItem.BackgroundBlurred].IsChecked = settings.Background == PanelBackground.Blurred;
        _items[TrayMenuItem.BackgroundSolid].IsChecked = settings.Background == PanelBackground.Solid;
        _items[TrayMenuItem.ColoursFollowWindows].IsChecked = settings.Colours == PanelColours.FollowWindows;
        _items[TrayMenuItem.ColoursDark].IsChecked = settings.Colours == PanelColours.Dark;
        _items[TrayMenuItem.ColoursLight].IsChecked = settings.Colours == PanelColours.Light;
        _items[TrayMenuItem.StartWithWindows].IsChecked = _startsWithWindows();
        _items[TrayMenuItem.Pause].IsChecked = _paused();
        UseColours(PanelLook.IsLightFor(settings.Colours) ? LightColours : DarkColours);
    }

    // The template's DynamicResources, so an open menu changes colour at once.
    private void UseColours(MenuColours colours)
    {
        ResourceDictionary resources = _menu.Resources;
        resources["TrayMenu.Background"] = Frozen(colours.Background);
        resources["TrayMenu.Border"] = Frozen(colours.Border);
        resources["TrayMenu.Text"] = Frozen(colours.Text);
        resources["TrayMenu.DisabledText"] = Frozen(colours.DisabledText);
        resources["TrayMenu.Highlight"] = Frozen(colours.Highlight);
        resources["TrayMenu.Separator"] = Frozen(colours.Separator);
    }

    private static SolidColorBrush Frozen(Color color)
    {
        SolidColorBrush brush = new(color);
        brush.Freeze();
        return brush;
    }

    // A greyed-out line above a group of items.
    private static void AddHeading(ItemCollection items, string text)
    {
        items.Add(new MenuItem { Header = text, IsEnabled = false });
    }

    private void Add(ItemCollection items, TrayMenuItem item, string text, Action onClick)
    {
        // A setting keeps the menu open after a click, left or right (WPF picks an item with
        // either), so several settings change in one go (the owner's choice); in the Look
        // submenu, both stay open. Esc or a click elsewhere closes it, as do Exit and the settings window's item. Checkable, so
        // screen readers and the GUI test read its tick (UI Automation's Toggle); ShowSettings
        // sets every tick again after WPF's own toggle at a click.
        bool setting = item is not (TrayMenuItem.Settings or TrayMenuItem.Exit);
        MenuItem menuItem = new() { Header = text, IsCheckable = setting, StaysOpenOnClick = setting };
        menuItem.Click += (_, _) =>
        {
            try
            {
                onClick();
            }
            finally
            {
                // Also when the click failed, so no tick stays as WPF toggled it.
                ShowSettings();
            }
        };
        items.Add(menuItem);
        _items[item] = menuItem;
    }

    private sealed record MenuColours(Color Background, Color Border, Color Text, Color DisabledText, Color Highlight, Color Separator);
}
