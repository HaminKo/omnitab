namespace OmniTab.Core;

/// <summary>Which window of the switcher's list is selected.</summary>
public sealed class Selection
{
    private readonly int _count;

    /// <summary>
    /// Starts one step away from the window in front. Alt+Tab starts on the second
    /// window, because the first one is the window in front: one Alt+Tab switches to the
    /// window used before it. When the window in front has no tile (the desktop or the
    /// taskbar), the first window is already one step away. Alt+Shift+Tab starts on the
    /// last window either way.
    /// </summary>
    /// <param name="count">How many windows the list has.</param>
    /// <param name="frontIsFirst">Whether the first window is the window in front.</param>
    /// <param name="backward">Opened with Alt+Shift+Tab.</param>
    public Selection(int count, bool frontIsFirst = true, bool backward = false)
    {
        _count = count;
        if (count == 0)
        {
            Index = -1;
        }
        else if (backward)
        {
            Index = count - 1;
        }
        else
        {
            Index = frontIsFirst && count > 1 ? 1 : 0;
        }
    }

    /// <summary>The selected window's place in the list, or -1 when the list is empty.</summary>
    public int Index { get; private set; }

    /// <summary>Selects the next window; after the last one comes the first.</summary>
    public void MoveForward()
    {
        Move(1);
    }

    /// <summary>Selects the window before; before the first one comes the last.</summary>
    public void MoveBack()
    {
        Move(-1);
    }

    /// <summary>Selects the window at this place in the list; nothing changes for a place outside it.</summary>
    public void MoveTo(int index)
    {
        if (index >= 0 && index < _count)
        {
            Index = index;
        }
    }

    private void Move(int step)
    {
        if (_count > 0)
        {
            Index = (Index + step + _count) % _count;
        }
    }
}
