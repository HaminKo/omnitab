using System.Collections.Generic;

namespace OmniTab.Core;

/// <summary>
/// Which windows get a tile, with the rules of Windows' own Alt+Tab
/// (docs/research/alt-tab.md): shown on screen, with a title, and one tile per group of
/// owned windows.
/// </summary>
public sealed class WindowFilter
{
    // Guards the owner walk against a loop of owners, which Windows shouldn't allow.
    private const int MaxOwnerDepth = 64;

    private readonly Dictionary<nint, WindowInfo> _byHandle = [];

    /// <param name="windows">All top-level windows, hidden ones included, front to back.</param>
    public WindowFilter(IReadOnlyList<WindowInfo> windows)
    {
        foreach (WindowInfo window in windows)
        {
            _byHandle[window.Handle] = window;
        }
    }

    /// <summary>Whether the window still exists.</summary>
    public bool Contains(nint handle)
    {
        return _byHandle.ContainsKey(handle);
    }

    /// <summary>
    /// The window that stands for the window's group: the top of its owner chain. A window
    /// with WS_EX_APPWINDOW starts a group of its own.
    /// </summary>
    public nint GroupOf(nint handle)
    {
        nint current = handle;
        for (int depth = 0; depth < MaxOwnerDepth; depth++)
        {
            if (!_byHandle.TryGetValue(current, out WindowInfo? window)
                || window.IsAppWindow
                || window.Owner == 0
                || !_byHandle.ContainsKey(window.Owner))
            {
                return current;
            }

            current = window.Owner;
        }

        return current;
    }

    /// <summary>Whether the window gets a tile in the switcher.</summary>
    public bool IsTile(WindowInfo window)
    {
        return TileOf(window.Handle) == window.Handle;
    }

    /// <summary>
    /// The tile that stands for the window: its group's tile, which may be another window
    /// of the group, or 0 when the group has none (e.g. the desktop or the taskbar).
    /// </summary>
    public nint TileOf(nint handle)
    {
        return TileOfGroup(GroupOf(handle));
    }

    /// <summary>
    /// The group's tile: the pop-up of the group used last if it can be a tile, else the
    /// top of the group if that can, else none (0).
    /// </summary>
    private nint TileOfGroup(nint group)
    {
        if (!_byHandle.TryGetValue(group, out WindowInfo? top))
        {
            return 0;
        }

        // The pop-up can belong to another group, through a WS_EX_APPWINDOW window between.
        if (top.LastActivePopup != group
            && _byHandle.TryGetValue(top.LastActivePopup, out WindowInfo? popup)
            && CanBeTile(popup)
            && GroupOf(popup.Handle) == group)
        {
            return popup.Handle;
        }

        return CanBeTile(top) ? group : 0;
    }

    // Shown on screen and with a title. A tool window counts as hidden, unless it also has
    // WS_EX_APPWINDOW.
    private static bool CanBeTile(WindowInfo window)
    {
        return window.IsVisible
            && !window.IsCloaked
            && (!window.IsToolWindow || window.IsAppWindow)
            && window.Title.Length > 0;
    }
}
