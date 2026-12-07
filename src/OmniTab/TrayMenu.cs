using System;
using System.Collections.Generic;
using System.Windows.Forms;
using OmniTab.Core;

namespace OmniTab;

/// <summary>The tray menu's items, also as the GUI test names them (<see cref="GuiTestContract.MenuMessage"/>).</summary>
public enum TrayMenuItem
{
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
/// OmniTab's menu: the tray icon's right-click menu in the user's copy. The GUI test's copy
/// has it without an icon, and the test clicks its items with a message. Each setting is one
/// click; its tick shows the settings as they are when the menu opens, Start with Windows as
/// Windows has it then.
/// </summary>
internal sealed class TrayMenu : IDisposable
{
    private readonly Dictionary<TrayMenuItem, ToolStripMenuItem> _items = [];
    private readonly Func<Settings> _settings;
    private readonly Func<bool> _startsWithWindows;
    private readonly Func<bool> _paused;

    /// <param name="settings">The settings in use.</param>
    /// <param name="changeSettings">Uses and saves these settings.</param>
    /// <param name="startsWithWindows">Whether Windows starts this copy at sign-in, read from the registry.</param>
    /// <param name="setStartWithWindows">Turns Start with Windows on or off.</param>
    /// <param name="paused">Whether OmniTab is paused.</param>
    /// <param name="setPaused">Pauses OmniTab, or goes on.</param>
    /// <param name="exit">Ends OmniTab.</param>
    public TrayMenu(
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

        ToolStripItemCollection items = Strip.Items;
        AddHeading(items, "Show the switcher on");
        Add(items, TrayMenuItem.EveryMonitor, "Every monitor", () => Change(s => s with { Monitors = MonitorMode.All }));
        Add(items, TrayMenuItem.ActiveMonitorOnly, "The active monitor only", () => Change(s => s with { Monitors = MonitorMode.Active }));
        items.Add(new ToolStripSeparator());
        AddHeading(items, "Active monitor");
        Add(items, TrayMenuItem.MouseMonitor, "The mouse's monitor", () => Change(s => s with { ActiveMonitor = ActiveMonitorMode.Cursor }));
        Add(items, TrayMenuItem.FrontWindowMonitor, "The front window's monitor", () => Change(s => s with { ActiveMonitor = ActiveMonitorMode.Foreground }));
        items.Add(new ToolStripSeparator());
        Add(
            items,
            TrayMenuItem.OnlyWindowsOnThisMonitor,
            "Each monitor shows only its own windows",
            () => Change(s => s with { OnlyWindowsOnThisMonitor = !s.OnlyWindowsOnThisMonitor }));

        // Set once and rarely changed, so in a submenu (docs/decisions.md).
        ToolStripMenuItem look = new("Look");
        items.Add(look);
        ToolStripItemCollection lookItems = look.DropDownItems;
        AddHeading(lookItems, "Background");
        Add(lookItems, TrayMenuItem.BackgroundSeeThrough, "See-through", () => Change(s => s with { Background = PanelBackground.SeeThrough }));
        Add(lookItems, TrayMenuItem.BackgroundBlurred, "Blurred", () => Change(s => s with { Background = PanelBackground.Blurred }));
        Add(lookItems, TrayMenuItem.BackgroundSolid, "Solid", () => Change(s => s with { Background = PanelBackground.Solid }));
        lookItems.Add(new ToolStripSeparator());
        AddHeading(lookItems, "Colours");
        Add(lookItems, TrayMenuItem.ColoursFollowWindows, "Follow Windows", () => Change(s => s with { Colours = PanelColours.FollowWindows }));
        Add(lookItems, TrayMenuItem.ColoursDark, "Dark", () => Change(s => s with { Colours = PanelColours.Dark }));
        Add(lookItems, TrayMenuItem.ColoursLight, "Light", () => Change(s => s with { Colours = PanelColours.Light }));
        items.Add(new ToolStripSeparator());

        // Read again at the click: Task Manager may have turned it off since the menu opened.
        Add(items, TrayMenuItem.StartWithWindows, "Start with Windows", () => setStartWithWindows(!startsWithWindows()));
        Add(items, TrayMenuItem.Pause, "Pause OmniTab", () => setPaused(!paused()));
        items.Add(new ToolStripSeparator());
        Add(items, TrayMenuItem.Exit, "Exit", () =>
        {
            Strip.Close();
            exit();
        });
        Strip.Opening += (_, _) => ShowSettings();

        // A click on an item, left or right (WinForms picks an item with either), keeps the
        // menu open with the ticks shown again, so several settings change in one go (the
        // owner's choice); in the Look submenu, both stay open. Esc or a click elsewhere
        // closes it, and Exit.
        Strip.Closing += KeepOpenAfterClick;
        look.DropDown.Closing += KeepOpenAfterClick;
    }

    public ContextMenuStrip Strip { get; } = new();

    /// <summary>Clicks this item, as the mouse would on the open menu.</summary>
    public void Click(TrayMenuItem item)
    {
        _items[item].PerformClick();
    }

    public void Dispose()
    {
        // Its items with it.
        Strip.Dispose();
    }

    // The ticks, and the active monitor's items greyed out while every monitor has a panel.
    // Start with Windows as the registry has it now.
    private void ShowSettings()
    {
        Settings settings = _settings();
        bool activeOnly = settings.Monitors == MonitorMode.Active;
        _items[TrayMenuItem.EveryMonitor].Checked = !activeOnly;
        _items[TrayMenuItem.ActiveMonitorOnly].Checked = activeOnly;
        _items[TrayMenuItem.MouseMonitor].Checked = settings.ActiveMonitor == ActiveMonitorMode.Cursor;
        _items[TrayMenuItem.FrontWindowMonitor].Checked = settings.ActiveMonitor == ActiveMonitorMode.Foreground;
        _items[TrayMenuItem.MouseMonitor].Enabled = activeOnly;
        _items[TrayMenuItem.FrontWindowMonitor].Enabled = activeOnly;
        _items[TrayMenuItem.OnlyWindowsOnThisMonitor].Checked = settings.OnlyWindowsOnThisMonitor;
        _items[TrayMenuItem.BackgroundSeeThrough].Checked = settings.Background == PanelBackground.SeeThrough;
        _items[TrayMenuItem.BackgroundBlurred].Checked = settings.Background == PanelBackground.Blurred;
        _items[TrayMenuItem.BackgroundSolid].Checked = settings.Background == PanelBackground.Solid;
        _items[TrayMenuItem.ColoursFollowWindows].Checked = settings.Colours == PanelColours.FollowWindows;
        _items[TrayMenuItem.ColoursDark].Checked = settings.Colours == PanelColours.Dark;
        _items[TrayMenuItem.ColoursLight].Checked = settings.Colours == PanelColours.Light;
        _items[TrayMenuItem.StartWithWindows].Checked = _startsWithWindows();
        _items[TrayMenuItem.Pause].Checked = _paused();
    }

    private static void KeepOpenAfterClick(object? sender, ToolStripDropDownClosingEventArgs e)
    {
        e.Cancel |= e.CloseReason == ToolStripDropDownCloseReason.ItemClicked;
    }

    // A greyed-out line above a group of items.
    private static void AddHeading(ToolStripItemCollection items, string text)
    {
        items.Add(new ToolStripMenuItem(text) { Enabled = false });
    }

    private void Add(ToolStripItemCollection items, TrayMenuItem item, string text, Action onClick)
    {
        ToolStripMenuItem menuItem = new(text);
        menuItem.Click += (_, _) =>
        {
            onClick();

            // Still open after a click (see Closing); the test copy's menu never is.
            if (Strip.Visible)
            {
                ShowSettings();
            }
        };
        items.Add(menuItem);
        _items[item] = menuItem;
    }
}
