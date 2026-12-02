using System.Collections.Generic;

namespace OmniTab.Core;

/// <summary>A key going down or up, as the keyboard hook saw it.</summary>
/// <param name="VirtualKey">The key's virtual-key code (<see cref="VirtualKeys"/>).</param>
/// <param name="IsDown">A press (or its auto-repeat) rather than a release.</param>
/// <param name="AltDown">Alt is held, as Windows reports it with the key.</param>
/// <param name="ShiftDown">Shift is held.</param>
/// <param name="CtrlDown">Ctrl is held.</param>
public readonly record struct KeyEvent(int VirtualKey, bool IsDown, bool AltDown, bool ShiftDown, bool CtrlDown);

/// <summary>What to do with a key.</summary>
/// <param name="Swallow">Keep the key from Windows and the program in front.</param>
/// <param name="Command">What to tell the switcher.</param>
public readonly record struct KeyResult(bool Swallow, SwitchCommand Command);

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
/// Windows sees a press without its release.
/// </summary>
public sealed class KeyRules
{
    // The keys held down, by which way their first press went. A release the hook never
    // saw (lock screen) leaves a key here, so its next press goes the same way once.
    private readonly HashSet<int> _swallowedKeys = [];
    private readonly HashSet<int> _passedKeys = [];

    // The Alt keys the hook saw go down and not yet up.
    private readonly HashSet<int> _altKeysDown = [];

    // A missed Alt press was reported; quiet until Windows says Alt is up.
    private bool _missedAltReported;

    /// <summary>Whether the switcher is open.</summary>
    public bool IsSwitching { get; private set; }

    /// <summary>A key went down or up.</summary>
    public KeyResult OnKey(KeyEvent key)
    {
        if (IsAlt(key.VirtualKey))
        {
            if (key.IsDown)
            {
                _altKeysDown.Add(key.VirtualKey);
            }
            else
            {
                _altKeysDown.Remove(key.VirtualKey);
            }

            // Never swallowed: a release Windows doesn't see leaves Alt stuck down.
            bool switches = !key.IsDown && IsSwitching;
            return new KeyResult(false, switches ? Close(SwitchCommand.Switch) : SwitchCommand.None);
        }

        if (!key.IsDown)
        {
            _passedKeys.Remove(key.VirtualKey);
            return new KeyResult(_swallowedKeys.Remove(key.VirtualKey), SwitchCommand.None);
        }

        // A key held since before the switcher opened: its repeats go where its press went.
        if (_passedKeys.Contains(key.VirtualKey))
        {
            return new KeyResult(false, SwitchCommand.None);
        }

        // A swallowed key stays swallowed while held, also after the switcher closed.
        SwitchCommand command = CommandFor(key);
        bool swallow = command != SwitchCommand.None || _swallowedKeys.Contains(key.VirtualKey);
        (swallow ? _swallowedKeys : _passedKeys).Add(key.VirtualKey);
        return new KeyResult(swallow, command);
    }

    /// <summary>
    /// Checked on a timer: whether Alt is down right now, as Windows sees it after every key
    /// the hook was shown. While switching, Alt up means it was released where the hook
    /// couldn't see it, so the switcher closes. Alt down without the hook having seen it go
    /// down means the hook missed it (docs/decisions.md).
    /// </summary>
    public AltCheckResult OnAltCheck(bool altDown)
    {
        if (!altDown)
        {
            // Forget presses whose release the hook missed (lock screen, Ctrl+Alt+Del).
            _altKeysDown.Clear();
            _missedAltReported = false;
            return new AltCheckResult(IsSwitching ? Close(SwitchCommand.CancelAltLost) : SwitchCommand.None, false);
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

    // Only Tab, the arrows and Esc do something while switching; every other key goes on
    // to the program in front (docs/decisions.md). Ctrl+Alt+Tab stays Windows' own, and so
    // does Alt+Tab with an Alt press the hook didn't see: Windows' switcher may be open then.
    private SwitchCommand CommandFor(KeyEvent key)
    {
        if (!IsSwitching)
        {
            if (key.VirtualKey == VirtualKeys.Tab && key.AltDown && _altKeysDown.Count > 0 && !key.CtrlDown)
            {
                IsSwitching = true;
                return key.ShiftDown ? SwitchCommand.OpenBack : SwitchCommand.OpenForward;
            }

            return SwitchCommand.None;
        }

        return key.VirtualKey switch
        {
            VirtualKeys.Tab => key.ShiftDown ? SwitchCommand.Back : SwitchCommand.Forward,
            VirtualKeys.Left or VirtualKeys.Up => SwitchCommand.Back,
            VirtualKeys.Right or VirtualKeys.Down => SwitchCommand.Forward,
            VirtualKeys.Escape => Close(SwitchCommand.Cancel),
            _ => SwitchCommand.None,
        };
    }

    private SwitchCommand Close(SwitchCommand command)
    {
        IsSwitching = false;
        return command;
    }
}
