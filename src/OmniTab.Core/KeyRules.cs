using System.Collections.Generic;

namespace OmniTab.Core;

/// <summary>A key going down or up, as the keyboard hook saw it.</summary>
/// <param name="VirtualKey">The key's virtual-key code (<see cref="VirtualKeys"/>).</param>
/// <param name="IsDown">A press (or its auto-repeat) rather than a release.</param>
/// <param name="AltDown">Alt is held, as Windows reports it with the key.</param>
/// <param name="ShiftDown">Shift is held.</param>
/// <param name="CtrlDown">Ctrl is held.</param>
/// <param name="WasDown">
/// Windows had the key down before this event. Only needed at the release of a key whose press
/// was swallowed (<see cref="KeyRules.PressWasSwallowed"/>); else false.
/// </param>
/// <param name="Time">When it came, in ms; only the time between two keys counts.</param>
public readonly record struct KeyEvent(int VirtualKey, bool IsDown, bool AltDown, bool ShiftDown, bool CtrlDown, bool WasDown, long Time);

/// <summary>What to do with a key.</summary>
/// <param name="Swallow">Keep the key from Windows and the program in front.</param>
/// <param name="Command">What to tell the switcher.</param>
/// <param name="Typed">For <see cref="SwitchCommand.Type"/>: the character, in lower case; else '\0'.</param>
/// <param name="NeedsHarmlessKey">
/// An Alt press in a typed switch: the hook sends a harmless key press, as at an Alt+Tab, so
/// the window in front doesn't see Alt alone and open its menu.
/// </param>
/// <param name="FreedStuckKey">
/// A release passed on although the key's press was swallowed, as Windows had the key down:
/// swallowed, it would have left the key stuck down.
/// </param>
public readonly record struct KeyResult(
    bool Swallow, SwitchCommand Command, char Typed = '\0', bool NeedsHarmlessKey = false, bool FreedStuckKey = false);

/// <summary>What the timer's Alt check found.</summary>
/// <param name="Command">What to tell the switcher.</param>
/// <param name="HookMissedAlt">
/// Alt is down although the hook never saw it go down, so Windows has probably removed the
/// hook: install it again. Reported once per Alt press.
/// </param>
public readonly record struct AltCheckResult(SwitchCommand Command, bool HookMissedAlt);

/// <summary>
/// Which keys the keyboard hook swallows, and what they tell the switcher. Plain code
/// without Win32 calls, so the rules that keep the keyboard safe can be unit-tested:
/// Alt is never swallowed, and every other key goes one way from its press to its
/// release (swallowed or passed on, never mixed), so no program and no key state in
/// Windows sees a press without its release. The exception is a key Windows has down after a
/// press the hook missed or answered too late: its release is passed on. Alt with one of the two hotkeys opens the
/// switcher, with every window or each monitor's own (Alt+Tab and Alt+` by default). While switching, every key but the
/// modifiers is swallowed, Delete closes the selected window, and letters, digits and Space
/// type a search; switching ends with the last Alt key's release (or the timer's Alt check
/// when the hook missed it), Enter, Esc, or a click on a tile. Once a character was typed,
/// Alt's release and the Alt check no longer end it, so typing goes on without Alt; another
/// window coming to the front does then, and Esc and Enter still do (docs/decisions.md).
/// </summary>
public sealed class KeyRules
{
    // A press this long after the key's last event isn't a repeat: a held key repeats after
    // 1 s at most (Windows' slowest setting), and the hook may be up to 1 s late.
    private const long NewPressMilliseconds = 2000;

    // The keys held down, by which way their first press went. A release the hook never
    // saw (lock screen, a window running as administrator in front) leaves a key here until
    // its next release, or its next press after NewPressMilliseconds.
    private readonly HashSet<int> _swallowedKeys = [];
    private readonly HashSet<int> _passedKeys = [];

    // When the hook last saw each of those keys.
    private readonly Dictionary<int, long> _lastSeen = [];

    // The Alt keys the hook saw go down and not yet up.
    private readonly HashSet<int> _altKeysDown = [];

    // A missed Alt press was reported; quiet until Windows says Alt is up.
    private bool _missedAltReported;

    // The two hotkeys' key codes; -1 for one turned off.
    private int _allWindowsKey;
    private int _ownWindowsKey;

    /// <summary>Rules with the default hotkeys, Alt+Tab and Alt+`.</summary>
    public KeyRules()
        : this(new Settings().AllWindowsKey, new Settings().OwnWindowsKey)
    {
    }

    /// <summary>Rules with these hotkeys.</summary>
    public KeyRules(Hotkey allWindowsKey, Hotkey ownWindowsKey)
    {
        SetHotkeys(allWindowsKey, ownWindowsKey);
    }

    /// <summary>Whether the switcher is open.</summary>
    public bool IsSwitching { get; private set; }

    /// <summary>
    /// Whether a character was typed in this switch: then it stays open without Alt held,
    /// until Esc, Enter, a click on a tile or another window coming to the front.
    /// </summary>
    public bool HasTyped { get; private set; }

    /// <summary>
    /// The hotkeys changed in the settings. An open switcher stays as it opened, and from now
    /// on these keys move its selection.
    /// </summary>
    public void SetHotkeys(Hotkey allWindowsKey, Hotkey ownWindowsKey)
    {
        _allWindowsKey = Hotkeys.VirtualKey(allWindowsKey);
        _ownWindowsKey = Hotkeys.VirtualKey(ownWindowsKey);
    }

    /// <summary>
    /// Whether the key's press was swallowed and its release not seen yet: at its release,
    /// <see cref="KeyEvent.WasDown"/> then decides whether Windows gets that.
    /// </summary>
    public bool PressWasSwallowed(int virtualKey)
    {
        return _swallowedKeys.Contains(virtualKey);
    }

    /// <summary>A key went down or up.</summary>
    public KeyResult OnKey(KeyEvent key)
    {
        if (IsAlt(key.VirtualKey))
        {
            // Once typed, Alt goes down and up with only swallowed keys between (Alt+Tab to move
            // on), so the window in front would open its menu: a harmless key at its press, not
            // at its repeats. Alt+Tab sends one at the switch's own Alt press.
            bool needsHarmlessKey = false;
            if (key.IsDown)
            {
                needsHarmlessKey = _altKeysDown.Add(key.VirtualKey) && IsSwitching && HasTyped;
            }
            else
            {
                _altKeysDown.Remove(key.VirtualKey);
            }

            // Never swallowed: a release Windows doesn't see leaves Alt stuck down. Only the
            // last Alt key's release switches: one tapped by accident while the other is held
            // doesn't, and none once typed. A release the hook missed is forgotten at the next
            // Alt check.
            bool switches = !key.IsDown && IsSwitching && !HasTyped && _altKeysDown.Count == 0;
            return new KeyResult(false, switches ? Close(SwitchCommand.Switch) : SwitchCommand.None, NeedsHarmlessKey: needsHarmlessKey);
        }

        if (!key.IsDown)
        {
            // Windows never records a swallowed press. So if it has the key down, a press reached
            // it that the hook missed (a window running as administrator in front) or answered
            // too late, and without this release the key would stay stuck down.
            bool pressSwallowed = _swallowedKeys.Remove(key.VirtualKey);
            _passedKeys.Remove(key.VirtualKey);
            _lastSeen.Remove(key.VirtualKey);
            return new KeyResult(pressSwallowed && !key.WasDown, SwitchCommand.None, FreedStuckKey: pressSwallowed && key.WasDown);
        }

        // The hook missed the last release, so this is a new press rather than a repeat. Not told
        // by the key being up in Windows: one that another program's hook swallows after this one
        // (a remapped key) is up there while held. Never for a swallowed Delete while switching: a
        // repeat that comes very late (Filter Keys) must not close a second window.
        if (_lastSeen.TryGetValue(key.VirtualKey, out long lastSeen)
            && key.Time - lastSeen > NewPressMilliseconds
            && !(IsSwitching && key.VirtualKey == VirtualKeys.Delete && PressWasSwallowed(key.VirtualKey)))
        {
            _swallowedKeys.Remove(key.VirtualKey);
            _passedKeys.Remove(key.VirtualKey);
        }

        _lastSeen[key.VirtualKey] = key.Time;

        // A key held since before the switcher opened: its repeats go where its press went.
        if (_passedKeys.Contains(key.VirtualKey))
        {
            return new KeyResult(false, SwitchCommand.None);
        }

        // A swallowed key stays swallowed while held, also after the switcher closed.
        bool wasSwitching = IsSwitching;
        (SwitchCommand command, char typed) = CommandFor(key);
        bool swallow = command != SwitchCommand.None
            || _swallowedKeys.Contains(key.VirtualKey)
            || (wasSwitching && !IsModifier(key.VirtualKey));
        (swallow ? _swallowedKeys : _passedKeys).Add(key.VirtualKey);
        return new KeyResult(swallow, command, typed);
    }

    /// <summary>
    /// The switcher was closed without the keyboard: a click on a tile switched. So the
    /// next hotkey with Alt still held opens it again, and other keys reach the program in front.
    /// </summary>
    public void EndSwitch()
    {
        Close(SwitchCommand.None);
    }

    /// <summary>
    /// Another window came to the front. Once typed, that ends the switch: the user clicked
    /// elsewhere or opened Start, so keys must reach that window. But not when the window that
    /// was in front closed or hid (Delete on its tile), as Windows then puts another in front.
    /// </summary>
    /// <param name="previousStillShows">The window in front before is still there and visible.</param>
    public SwitchCommand OnFrontChanged(bool previousStillShows)
    {
        return IsSwitching && HasTyped && previousStillShows ? Close(SwitchCommand.CancelFrontChanged) : SwitchCommand.None;
    }

    /// <summary>
    /// Checked on a timer: whether Alt is down right now, as Windows sees it after every key
    /// the hook was shown. While switching, Alt up means it was released where the hook
    /// couldn't see it, so the switcher closes; not once typed, when Alt is up on purpose. Alt
    /// down without the hook having seen it go down means the hook missed it (docs/decisions.md).
    /// </summary>
    public AltCheckResult OnAltCheck(bool altDown)
    {
        if (!altDown)
        {
            // Forget presses whose release the hook missed (lock screen, Ctrl+Alt+Del).
            _altKeysDown.Clear();
            _missedAltReported = false;
            return new AltCheckResult(IsSwitching && !HasTyped ? Close(SwitchCommand.CancelAltLost) : SwitchCommand.None, false);
        }

        // Once per press: a hook installed again while Alt is held still hasn't seen it go down.
        bool missed = _altKeysDown.Count == 0 && !_missedAltReported;
        _missedAltReported |= missed;
        return new AltCheckResult(SwitchCommand.None, missed);
    }

    private static bool IsAlt(int virtualKey)
    {
        return virtualKey is VirtualKeys.Alt or VirtualKeys.LeftAlt or VirtualKeys.RightAlt;
    }

    // Passed on while switching: OmniTab reads Shift and Ctrl from Windows' key state, and a
    // modifier still held when the switch ends must work in the next shortcut.
    private static bool IsModifier(int virtualKey)
    {
        return virtualKey is VirtualKeys.Shift or VirtualKeys.LeftShift or VirtualKeys.RightShift
            or VirtualKeys.Control or VirtualKeys.LeftControl or VirtualKeys.RightControl
            or VirtualKeys.LeftWindows or VirtualKeys.RightWindows;
    }

    // Only Tab, the hotkeys, the arrows, Delete, Enter, Esc, Backspace and the keys that type do
    // something while switching, with or without Alt held; either hotkey moves the selection, and
    // the filter stays as it opened. Ctrl with Alt and a hotkey stays the programs' or Windows'
    // own (Ctrl+Alt+Tab, AltGr), and so does a hotkey with an Alt press the hook didn't see:
    // Windows' switcher may be open then. Delete
    // closes one window per press: not its repeats, so a held key can't close a row of windows,
    // and not with Ctrl, so Ctrl+Alt+Del never does. Enter switches only at its press, so one
    // held since the last switch can't end the next. A held letter or Backspace repeats, as in
    // a text box.
    private (SwitchCommand Command, char Typed) CommandFor(KeyEvent key)
    {
        if (!IsSwitching)
        {
            bool opens = key.AltDown && _altKeysDown.Count > 0 && !key.CtrlDown;
            if (opens && (key.VirtualKey == _allWindowsKey || key.VirtualKey == _ownWindowsKey))
            {
                IsSwitching = true;
                return (SwitchCommands.Open(filtered: key.VirtualKey == _ownWindowsKey, backward: key.ShiftDown), '\0');
            }

            return (SwitchCommand.None, '\0');
        }

        // Not with Ctrl: Ctrl+Alt+letter is another program's shortcut, or a character of
        // AltGr's on some layouts, rather than a search.
        if (!key.CtrlDown && TypedBy(key.VirtualKey) is char typed)
        {
            HasTyped = true;
            return (SwitchCommand.Type, typed);
        }

        if (key.VirtualKey == VirtualKeys.Tab || key.VirtualKey == _allWindowsKey || key.VirtualKey == _ownWindowsKey)
        {
            return (key.ShiftDown ? SwitchCommand.Back : SwitchCommand.Forward, '\0');
        }

        SwitchCommand command = key.VirtualKey switch
        {
            VirtualKeys.Left => SwitchCommand.Back,
            VirtualKeys.Right => SwitchCommand.Forward,
            VirtualKeys.Up => SwitchCommand.Up,
            VirtualKeys.Down => SwitchCommand.Down,
            VirtualKeys.Delete when !key.CtrlDown && !_swallowedKeys.Contains(key.VirtualKey) => SwitchCommand.CloseWindow,
            VirtualKeys.Enter when !_swallowedKeys.Contains(key.VirtualKey) => Close(SwitchCommand.Enter),
            VirtualKeys.Escape => Close(SwitchCommand.Cancel),
            VirtualKeys.Backspace => SwitchCommand.Erase,
            _ => SwitchCommand.None,
        };
        return (command, '\0');
    }

    // The character a key types into the search, in lower case, as titles and program names
    // are matched with case ignored; null for a key that types none. From the key's code, not the layout's
    // character, so the US and Korean layouts type the same letters (docs/decisions.md).
    private static char? TypedBy(int virtualKey)
    {
        return virtualKey switch
        {
            >= VirtualKeys.A and <= VirtualKeys.Z => (char)('a' + (virtualKey - VirtualKeys.A)),
            >= VirtualKeys.Digit0 and <= VirtualKeys.Digit0 + 9 => (char)('0' + (virtualKey - VirtualKeys.Digit0)),
            >= VirtualKeys.NumPad0 and <= VirtualKeys.NumPad0 + 9 => (char)('0' + (virtualKey - VirtualKeys.NumPad0)),
            VirtualKeys.Space => ' ',
            _ => null,
        };
    }

    private SwitchCommand Close(SwitchCommand command)
    {
        IsSwitching = false;
        HasTyped = false;
        return command;
    }
}
