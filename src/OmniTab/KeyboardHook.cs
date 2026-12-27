using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using OmniTab.Core;
using static OmniTab.NativeMethods;

namespace OmniTab;

/// <summary>
/// The low-level keyboard hook, on a thread of its own. Windows calls the hook on the
/// thread that installed it and waits at most 1 second for each key, so this thread does
/// nothing else: it decides with <see cref="KeyRules"/> and hands the commands on. When
/// Windows has removed the hook, which it does without notice, this thread installs it again.
/// Windows also tells this thread when another window comes to the front, which ends a switch
/// once typed (<see cref="KeyRules.OnFrontChanged"/>).
/// </summary>
internal sealed class KeyboardHook : IDisposable
{
    // How often Alt is checked (docs/decisions.md: twice a second).
    private const uint AltCheckMilliseconds = 500;

    // An unassigned key code: no program acts on it.
    private const ushort HarmlessKey = 0xE8;

    // In dwExtraInfo of the keys OmniTab sends itself, so its own hook lets them pass ("Omni").
    private const nuint OwnInputMarker = 0x4F6D6E69;

    private const uint WM_APP_END_SWITCH = WM_APP;

    // The hotkeys changed: wParam the all-windows one, lParam the own-windows one (Hotkey).
    private const uint WM_APP_SET_HOTKEYS = WM_APP + 1;

    private static readonly INPUT[] HarmlessKeyPressAndRelease = [HarmlessKeyInput(0), HarmlessKeyInput(KEYEVENTF_KEYUP)];

    // Used only on the hook's thread, after the constructor.
    private readonly KeyRules _rules;
    private readonly Action<SwitchCommand, char> _onCommand;
    private readonly Action<bool> _onReinstalled;
    private readonly Action<DateTime, long, bool> _onOpenKeySent;
    private readonly Action _onStuckKeyFreed;

    // Kept in a field: Windows holds only a pointer to it, which the garbage collector
    // doesn't see.
    private readonly LowLevelKeyboardProc _callback;
    private readonly WinEventProc _frontCallback;
    private readonly Thread _thread;
    private uint _threadId;
    private Exception? _startError;

    // Used only on the hook's thread.
    private nint _hook;

    // The window in front, as this thread last heard; used only on the hook's thread.
    private nint _front;

    /// <param name="onCommand">
    /// Called on the hook's thread for each command, with the character a
    /// <see cref="SwitchCommand.Type"/> typed ('\0' for the others); must return at once.
    /// </param>
    /// <param name="onReinstalled">
    /// Called on the hook's thread after the hook was found missing and installed again
    /// (true) or couldn't be (false, tried again at the next Alt press); must return at once.
    /// </param>
    /// <param name="onOpenKeySent">
    /// Called on a thread-pool thread after each harmless key press at an open (Alt with a hotkey): the hotkey's
    /// clock time, the ms from the Tab until the press returned, and whether Alt was still
    /// down then; must return at once.
    /// </param>
    /// <param name="onStuckKeyFreed">
    /// Called on the hook's thread when a key's release was passed on because Windows still had
    /// the key down (<see cref="KeyResult.FreedStuckKey"/>); must return at once.
    /// </param>
    /// <param name="settings">The settings whose hotkeys open the switcher (<see cref="SetHotkeys"/>).</param>
    public KeyboardHook(
        Action<SwitchCommand, char> onCommand,
        Action<bool> onReinstalled,
        Action<DateTime, long, bool> onOpenKeySent,
        Action onStuckKeyFreed,
        Settings settings)
    {
        _rules = new KeyRules(settings.AllWindowsKey, settings.OwnWindowsKey);
        _onCommand = onCommand;
        _onReinstalled = onReinstalled;
        _onOpenKeySent = onOpenKeySent;
        _onStuckKeyFreed = onStuckKeyFreed;
        _callback = OnKey;
        _frontCallback = OnFrontChanged;
        using ManualResetEventSlim started = new();
        _thread = new Thread(() => Run(started))
        {
            IsBackground = true,
            Name = "Keyboard hook",
            // A busy PC must not make the hook miss its 1-second limit.
            Priority = ThreadPriority.Highest,
        };
        _thread.Start();
        started.Wait();
        if (_startError != null)
        {
            throw _startError;
        }
    }

    public void Dispose()
    {
        if (_thread.IsAlive)
        {
            PostThreadMessageW(_threadId, WM_QUIT, 0, 0);
            _thread.Join();
        }
    }

    /// <summary>
    /// The switch ended without the keyboard (a click on a tile), so the next hotkey with Alt
    /// held opens the switcher again. Keys the hook handles before this message arrives
    /// still count as switching; the app ignores their commands.
    /// </summary>
    public void EndSwitch()
    {
        PostThreadMessageW(_threadId, WM_APP_END_SWITCH, 0, 0);
    }

    /// <summary>
    /// The settings changed: their hotkeys open the switcher from the next press the hook
    /// handles after this message.
    /// </summary>
    public void SetHotkeys(Settings settings)
    {
        PostThreadMessageW(_threadId, WM_APP_SET_HOTKEYS, (nint)settings.AllWindowsKey, (nint)settings.OwnWindowsKey);
    }

    private void Run(ManualResetEventSlim started)
    {
        _threadId = GetCurrentThreadId();

        // Creates the thread's message queue, so Dispose can post WM_QUIT to it.
        PeekMessageW(out _, 0, 0, 0, PM_NOREMOVE);

        _hook = Install();
        if (_hook == 0)
        {
            _startError = new Win32Exception(Marshal.GetLastPInvokeError(), "The keyboard hook couldn't be installed.");
            started.Set();
            return;
        }

        // On this thread, not the app's: Windows updates a key's state only after the hook
        // has returned, so here Alt can only be up without the hook having seen it if the
        // hook really missed it.
        nuint timer = SetTimer(0, 0, AltCheckMilliseconds, 0);
        if (timer == 0)
        {
            _startError = new Win32Exception(Marshal.GetLastPInvokeError(), "The timer for the Alt check couldn't be set.");
            UnhookWindowsHookEx(_hook);
            started.Set();
            return;
        }

        // On this thread, not the app's: a typed switch then ends when another window comes to
        // the front also while the app's thread is busy or stuck, and in order with the keys,
        // so no message from the app can end the next Alt+Tab's switch instead (docs/decisions.md).
        _front = GetForegroundWindow();
        nint frontHook = SetWinEventHook(
            EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND, 0, _frontCallback, 0, 0, WINEVENT_OUTOFCONTEXT);
        if (frontHook == 0)
        {
            _startError = new Win32Exception("SetWinEventHook for the window in front failed on the hook's thread.");
            KillTimer(0, timer);
            UnhookWindowsHookEx(_hook);
            started.Set();
            return;
        }

        started.Set();
        try
        {
            // Windows calls the hook from inside GetMessageW. It returns 0 for WM_QUIT.
            while (GetMessageW(out MSG message, 0, 0, 0) > 0)
            {
                switch (message.message)
                {
                    case WM_TIMER:
                        CheckAlt();
                        break;
                    case WM_APP_END_SWITCH:
                        _rules.EndSwitch();
                        break;
                    case WM_APP_SET_HOTKEYS:
                        _rules.SetHotkeys((Hotkey)message.wParam, (Hotkey)message.lParam);
                        break;
                }
            }
        }
        finally
        {
            UnhookWinEvent(frontHook);
            KillTimer(0, timer);
            if (_hook != 0)
            {
                UnhookWindowsHookEx(_hook);
            }
        }
    }

    private nint Install()
    {
        return SetWindowsHookExW(WH_KEYBOARD_LL, _callback, GetModuleHandleW(null), 0);
    }

    private void CheckAlt()
    {
        AltCheckResult check = _rules.OnAltCheck(IsDown(VirtualKeys.Alt));
        Send(check.Command, '\0');
        if (check.HookMissedAlt)
        {
            // The old one first: two hooks of OmniTab's at once would each see every key.
            // Removing a hook Windows already removed just fails.
            if (_hook != 0)
            {
                UnhookWindowsHookEx(_hook);
            }

            _hook = Install();
            _onReinstalled(_hook != 0);
        }
    }

    private nint OnKey(int nCode, nint wParam, nint lParam)
    {
        if (nCode == HC_ACTION)
        {
            KBDLLHOOKSTRUCT key = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
            if ((key.flags & LLKHF_INJECTED) != 0 && key.dwExtraInfo == OwnInputMarker)
            {
                return CallNextHookEx(0, nCode, wParam, lParam);
            }

            // Shift's and Ctrl's state is up to date here; only the key being handled isn't:
            // Windows updates it after the hooks, so WasDown is its state before this event. It
            // reads as up when Windows refuses to tell (a window running as administrator just
            // came to the front); a swallowed key's release then stays swallowed. Asked only when
            // it counts: reading a key's state can take the "pressed since the last call" bit from
            // another program that polls it.
            int virtualKey = (int)key.vkCode;
            bool isDown = (key.flags & LLKHF_UP) == 0;
            KeyResult result = _rules.OnKey(new KeyEvent(
                virtualKey,
                isDown,
                AltDown: (key.flags & LLKHF_ALTDOWN) != 0,
                ShiftDown: IsDown(VirtualKeys.Shift),
                CtrlDown: IsDown(VirtualKeys.Control),
                WasDown: !isDown && _rules.PressWasSwallowed(virtualKey) && IsDown(virtualKey),
                Time: Environment.TickCount64));
            Send(result.Command, result.Typed);
            if (result.FreedStuckKey)
            {
                _onStuckKeyFreed();
            }

            if (SwitchCommands.Opens(result.Command))
            {
                // From here, not an event that may have come before: a window closed with nothing
                // put in front leaves the last event's window, which no longer shows.
                _front = GetForegroundWindow();

                // Not sent here: SendInput waits for every program's keyboard hook, and right
                // after a monitor was plugged in it took 799 and 861 ms in this callback (To do
                // 13; the switch's own press once took 1,248 ms), close to Windows' limit of
                // 1 s, past which the hotkey would reach Windows and the hook could be removed.
                long pressed = Stopwatch.GetTimestamp();
                ThreadPool.QueueUserWorkItem(_ => SendOpenKey(pressed));
            }
            else if (result.NeedsHarmlessKey)
            {
                ThreadPool.QueueUserWorkItem(_ => SendHarmlessKey());
            }

            if (result.Swallow)
            {
                return 1;
            }
        }

        return CallNextHookEx(0, nCode, wParam, lParam);
    }

    // Windows calls it from inside GetMessageW, as it does the keyboard hook, so the two never
    // run at once. A window that closes is hidden before Windows puts another in front, so
    // "still shows" tells a click elsewhere from the window in front closing (Delete on it).
    // A closing Store app is cloaked rather than hidden, and a program may minimize instead of
    // closing: those read as still there, so the switch ends, the safe way; the cloaked check
    // (WindowCloser.IsGone) asks DWM, which this thread mustn't wait for. With no window in
    // front at the Alt+Tab, any window coming to the front ends a typed switch.
    private void OnFrontChanged(nint winEventHook, uint eventType, nint hwnd, int idObject, int idChild, uint eventThread, uint eventTime)
    {
        if (hwnd == 0 || hwnd == _front)
        {
            return;
        }

        bool previousStillShows = _front == 0 || IsWindowVisible(_front);
        _front = hwnd;
        Send(_rules.OnFrontChanged(previousStillShows), '\0');
    }

    // On a thread-pool thread. Usually it comes within a few ms, long before Alt's release;
    // when SendInput is slow it may come after it (Notepad then shows its menu key letters
    // once), so the callback says whether Alt was still down. pressed: the Stopwatch
    // timestamp of the Tab, so the time includes the wait for a pool thread.
    private void SendOpenKey(long pressed)
    {
        SendHarmlessKey();
        bool altDown = IsDown(VirtualKeys.Alt);
        TimeSpan took = Stopwatch.GetElapsedTime(pressed);
        _onOpenKeySent(DateTime.Now - took, (long)took.TotalMilliseconds, altDown);
    }

    // The swallowed Tab leaves the program in front seeing Alt go down and up with nothing
    // between, which opens its menu (Notepad shows its menu key letters). A harmless key
    // while Alt is held prevents that. Blocked without notice when the program in front runs
    // as administrator, but then the hook sees no keys there anyway. Sent at an Alt+Tab
    // (SendOpenKey), and by WindowSwitcher.
    public static void SendHarmlessKey()
    {
        SendInput((uint)HarmlessKeyPressAndRelease.Length, HarmlessKeyPressAndRelease, Marshal.SizeOf<INPUT>());
    }

    private static INPUT HarmlessKeyInput(uint flags)
    {
        return new INPUT
        {
            type = INPUT_KEYBOARD,
            u = new InputUnion { ki = new KEYBDINPUT { wVk = HarmlessKey, dwFlags = flags, dwExtraInfo = OwnInputMarker } },
        };
    }

    private void Send(SwitchCommand command, char typed)
    {
        if (command != SwitchCommand.None)
        {
            _onCommand(command, typed);
        }
    }

    private static bool IsDown(int virtualKey)
    {
        return GetAsyncKeyState(virtualKey) < 0;
    }
}
