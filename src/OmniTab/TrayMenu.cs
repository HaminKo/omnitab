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
    Exit,
}

/// <summary>
/// OmniTab's menu: the tray icon's right-click menu in the user's copy. The GUI test's copy
/// has it without an icon, and the test clicks its items with a message. Each setting is one
/// click; its tick shows the settings as they are when the menu opens.
/// </summary>
internal sealed class TrayMenu : IDisposable
{
    private readonly Dictionary<TrayMenuItem, ToolStripMenuItem> _items = [];
    private readonly Func<Settings> _settings;

    /// <param name="settings">The settings in use.</param>
    /// <param name="changeSettings">Uses and saves these settings.</param>
    /// <param name="exit">Ends OmniTab.</param>
    public TrayMenu(Func<Settings> settings, Action<Settings> changeSettings, Action exit)
    {
        _settings = settings;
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
        Add(TrayMenuItem.Exit, "Exit", exit);
        Strip.Opening += (_, _) => ShowSettings();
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
    }

    // A greyed-out line above a group of items.
    private void AddHeading(string text)
    {
        Strip.Items.Add(new ToolStripMenuItem(text) { Enabled = false });
    }

    private void Add(TrayMenuItem item, string text, Action onClick)
    {
        ToolStripMenuItem menuItem = new(text);
        menuItem.Click += (_, _) => onClick();
        Strip.Items.Add(menuItem);
        _items[item] = menuItem;
    }
}
