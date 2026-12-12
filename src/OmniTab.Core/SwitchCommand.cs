namespace OmniTab.Core;

/// <summary>What the keyboard tells the switcher to do.</summary>
public enum SwitchCommand
{
    /// <summary>Nothing.</summary>
    None,

    /// <summary>Alt+Tab: open the switcher, one step forward from the window in front.</summary>
    OpenForward,

    /// <summary>Alt+Shift+Tab: open the switcher, one step back from the window in front.</summary>
    OpenBack,

    /// <summary>Select the next window.</summary>
    Forward,

    /// <summary>Select the window before.</summary>
    Back,

    /// <summary>Select the tile in the row above.</summary>
    Up,

    /// <summary>Select the tile in the row below.</summary>
    Down,

    /// <summary>Delete: close the selected window; the switcher stays open.</summary>
    CloseWindow,

    /// <summary>Alt was released: switch to the selected window.</summary>
    Switch,

    /// <summary>Esc: close the switcher without switching.</summary>
    Cancel,

    /// <summary>
    /// Alt was released where the hook couldn't see it (lock screen, UAC prompt,
    /// Ctrl+Alt+Del): close the switcher without switching.
    /// </summary>
    CancelAltLost,

    /// <summary>A letter, digit or Space: add it to the search (<see cref="KeyResult.Typed"/>).</summary>
    Type,

    /// <summary>Backspace: remove the search's last character.</summary>
    Erase,

    /// <summary>Enter: switch to the selected window, with or without Alt held.</summary>
    Enter,

    /// <summary>
    /// Once a character was typed, another window came to the front (a click elsewhere, the
    /// Start menu): close the switcher without switching.
    /// </summary>
    CancelFrontChanged,
}
