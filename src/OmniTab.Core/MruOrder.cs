using System.Collections.Generic;
using System.Linq;

namespace OmniTab.Core;

/// <summary>
/// The windows in the order they were last in front, most recent first. Before OmniTab
/// has seen a window in front, it keeps Windows' order (front to back) behind the others.
/// </summary>
public sealed class MruOrder
{
    private readonly List<nint> _handles = [];

    // The group of each window seen in front, as the last Arrange found it (WindowFilter.GroupOf).
    private readonly Dictionary<nint, nint> _groupOf = [];

    /// <summary>The windows seen in front, most recent first.</summary>
    public IReadOnlyList<nint> Handles => _handles;

    /// <summary>The window came to the front.</summary>
    public void MoveToFront(nint handle)
    {
        _handles.Remove(handle);
        _handles.Insert(0, handle);
    }

    /// <summary>
    /// The switcher's list: the windows that get a tile, the one used last first. Forgets
    /// the windows that no longer exist, so a new window with a reused handle starts unseen;
    /// one that closed leaves its place to the top of its group, if that's still there, so a
    /// closed dialog's main window takes the dialog's place.
    /// </summary>
    /// <param name="windows">All top-level windows, hidden ones included, front to back.</param>
    public IReadOnlyList<WindowInfo> Arrange(IReadOnlyList<WindowInfo> windows)
    {
        WindowFilter filter = new(windows);
        List<nint> kept = [];
        foreach (nint handle in _handles)
        {
            nint stays = filter.Contains(handle) ? handle
                : _groupOf.TryGetValue(handle, out nint group) && filter.Contains(group) ? group
                : 0;
            if (stays != 0 && !kept.Contains(stays))
            {
                kept.Add(stays);
            }
        }

        _handles.Clear();
        _handles.AddRange(kept);
        _groupOf.Clear();
        foreach (nint handle in _handles)
        {
            _groupOf[handle] = filter.GroupOf(handle);
        }

        // A dialog in front counts for its whole group, whose tile may be another window.
        Dictionary<nint, int> rankOfGroup = [];
        for (int rank = 0; rank < _handles.Count; rank++)
        {
            rankOfGroup.TryAdd(filter.GroupOf(_handles[rank]), rank);
        }

        // OrderBy keeps Windows' order among windows with the same rank (the unseen ones).
        return windows
            .Where(filter.IsTile)
            .OrderBy(window => rankOfGroup.GetValueOrDefault(filter.GroupOf(window.Handle), int.MaxValue))
            .ToList();
    }
}
