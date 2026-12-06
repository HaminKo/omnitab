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

        AddHeading("Show the switcher on");
        Add(TrayMenuItem.EveryMonitor, "Every monitor", () => Change(s => s with { Monitors = MonitorMode.All }));
        Add(TrayMenuItem.ActiveMonitorOnly, "The active monitor only", () => Change(s => s with { Monitors = MonitorMode.Active }));
        Strip.Items.Add(new ToolStripSeparator());
        AddHeading("Active monitor");
        Add(TrayMenuItem.MouseMonitor, "The mouse's monitor", () => Change(s => s with { ActiveMonitor = ActiveMonitorMode.Cursor }));
        Add(TrayMenuItem.FrontWindowMonitor, "The front window's monitor", () => Change(s => s with { ActiveMonitor = ActiveMonitorMode.Foreground }));
        Strip.Items.Add(new ToolStripSeparator());
        Add(
            TrayMenuItem.OnlyWindowsOnThisMonitor,
            "Each monitor shows only its own windows",
            () => Change(s => s with { OnlyWindowsOnThisMonitor = !s.OnlyWindowsOnThisMonitor }));
        Strip.Items.Add(new ToolStripSeparator());

        // Read again at the click: Task Manager may have turned it off since the menu opened.
        Add(TrayMenuItem.StartWithWindows, "Start with Windows", () => setStartWithWindows(!startsWithWindows()));
        Add(TrayMenuItem.Pause, "Pause OmniTab", () => setPaused(!paused()));
        Strip.Items.Add(new ToolStripSeparator());
        Add(TrayMenuItem.Exit, "Exit", () =>
        {
            Strip.Close();
            exit();
        });
        Strip.Opening += (_, _) => ShowSettings();

        // A click on an item, left or right (WinForms picks an item with either), keeps the
        // menu open with the ticks shown again, so several settings change in one go (the
        // owner's choice). Esc or a click elsewhere closes it, and Exit.
        Strip.Closing += (_, e) => e.Cancel |= e.CloseReason == ToolStripDropDownCloseReason.ItemClicked;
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
        _items[TrayMenuItem.StartWithWindows].Checked = _startsWithWindows();
        _items[TrayMenuItem.Pause].Checked = _paused();
    }

    // A greyed-out line above a group of items.
    private void AddHeading(string text)
    {
        Strip.Items.Add(new ToolStripMenuItem(text) { Enabled = false });
    }

    private void Add(TrayMenuItem item, string text, Action onClick)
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
        Strip.Items.Add(menuItem);
        _items[item] = menuItem;
    }
}
