namespace OmniTab.Core;

/// <summary>Which window of the switcher's list is selected.</summary>
public sealed class Selection
{
    private readonly int _count;

    /// <summary>
    /// Starts on the second window, because the first one is the window in front:
    /// one Alt+Tab switches to the window used before it.
    /// </summary>
    public Selection(int count)
    {
        _count = count;
        Index = count > 1 ? 1 : count - 1;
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

    private void Move(int step)
    {
        if (_count > 0)
        {
            Index = (Index + step + _count) % _count;
        }
    }
}
