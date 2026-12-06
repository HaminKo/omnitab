using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace OmniTab;

/// <summary>The tray menu's items, also as the GUI test names them (<see cref="GuiTestContract.MenuMessage"/>).</summary>
public enum TrayMenuItem
{
    Exit,
}

/// <summary>
/// OmniTab's menu: the tray icon's right-click menu in the user's copy. The GUI test's copy
/// has it without an icon, and the test clicks its items with a message.
/// </summary>
internal sealed class TrayMenu : IDisposable
{
    private readonly Dictionary<TrayMenuItem, ToolStripMenuItem> _items = [];

    /// <param name="exit">Ends OmniTab.</param>
    public TrayMenu(Action exit)
    {
        Add(TrayMenuItem.Exit, "Exit", exit);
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

    private void Add(TrayMenuItem item, string text, Action onClick)
    {
        ToolStripMenuItem menuItem = new(text);
        menuItem.Click += (_, _) => onClick();
        Strip.Items.Add(menuItem);
        _items[item] = menuItem;
    }
}
