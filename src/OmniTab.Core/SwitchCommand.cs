namespace OmniTab.Core;

/// <summary>What the keyboard tells the switcher to do.</summary>
public enum SwitchCommand
{
    /// <summary>Nothing.</summary>
    None,

    /// <summary>
    /// Alt with the all-windows hotkey (Alt+Tab by default): open the switcher, one step
    /// forward from the window in front.
    /// </summary>
    OpenForward,

    /// <summary>The same with Shift: open the switcher, one step back from the window in front.</summary>
    OpenBack,

    /// <summary>
    /// Alt with the own-windows hotkey (Alt+` by default): open the switcher with the window
    /// filter, each monitor listing its own windows, one step forward.
    /// </summary>
    OpenFilteredForward,

    /// <summary>The same with Shift: open it with the window filter, one step back.</summary>
    OpenFilteredBack,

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

/// <summary>What the four commands that open the switcher have in common.</summary>
public static class SwitchCommands
{
    /// <summary>Whether the command opens the switcher.</summary>
    public static bool Opens(SwitchCommand command)
    {
        return command is SwitchCommand.OpenForward or SwitchCommand.OpenBack
            or SwitchCommand.OpenFilteredForward or SwitchCommand.OpenFilteredBack;
    }

    /// <summary>The command that opens the switcher this way.</summary>
    /// <param name="filtered">Each monitor lists only its own windows.</param>
    /// <param name="backward">One step back from the window in front, as with Shift.</param>
    public static SwitchCommand Open(bool filtered, bool backward)
    {
        return (filtered, backward) switch
        {
            (false, false) => SwitchCommand.OpenForward,
            (false, true) => SwitchCommand.OpenBack,
            (true, false) => SwitchCommand.OpenFilteredForward,
            (true, true) => SwitchCommand.OpenFilteredBack,
        };
    }
}
