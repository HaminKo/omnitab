using System;
using System.ComponentModel;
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
/// </summary>
internal sealed class KeyboardHook : IDisposable
{
    // How often Alt is checked (docs/decisions.md: twice a second).
    private const uint AltCheckMilliseconds = 500;

    // An unassigned key code: no program acts on it.
    private const ushort HarmlessKey = 0xE8;

    // In dwExtraInfo of the keys OmniTab sends itself, so its own hook lets them pass ("Omni").
    private const nuint OwnInputMarker = 0x4F6D6E69;

    // Temporary test commands until To do 6 (the console's "unhook" and "stall").
    private const uint WM_APP_REMOVE_FOR_TEST = WM_APP;
    private const uint WM_APP_STALL_FOR_TEST = WM_APP + 1;

    private const uint WM_APP_END_SWITCH = WM_APP + 2;

    // Windows removes a hook at its 11th timeout (docs/research/alt-tab.md), so one more.
    private const int KeysToStall = 12;

    // Longer than the most Windows waits for a hook (1 second).
    private const int StallMilliseconds = 1200;

    private static readonly INPUT[] HarmlessKeyPressAndRelease = [HarmlessKeyInput(0), HarmlessKeyInput(KEYEVENTF_KEYUP)];

    private readonly KeyRules _rules = new();
    private readonly Action<SwitchCommand> _onCommand;
    private readonly Action<bool> _onReinstalled;

    // Kept in a field: Windows holds only a pointer to it, which the garbage collector
    // doesn't see.
    private readonly LowLevelKeyboardProc _callback;
    private readonly Thread _thread;
    private uint _threadId;
    private Exception? _startError;

    // Used only on the hook's thread.
    private nint _hook;
    private int _keysToStall;

    /// <param name="onCommand">Called on the hook's thread for each command; must return at once.</param>
    /// <param name="onReinstalled">
    /// Called on the hook's thread after the hook was found missing and installed again
    /// (true) or couldn't be (false, tried again at the next Alt press); must return at once.
    /// </param>
    public KeyboardHook(Action<SwitchCommand> onCommand, Action<bool> onReinstalled)
    {
        _onCommand = onCommand;
        _onReinstalled = onReinstalled;
        _callback = OnKey;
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
    /// The switch ended without the keyboard (a click on a tile), so the next Tab with Alt
    /// held opens the switcher again. Keys the hook handles before this message arrives
    /// still count as switching; the app ignores their commands.
    /// </summary>
    public void EndSwitch()
    {
        PostThreadMessageW(_threadId, WM_APP_END_SWITCH, 0, 0);
    }

    /// <summary>For testing: removes the hook the way Windows would, without notice.</summary>
    public void RemoveForTest()
    {
        PostThreadMessageW(_threadId, WM_APP_REMOVE_FOR_TEST, 0, 0);
    }

    /// <summary>For testing: the hook takes longer than Windows allows for the next 12 keys.</summary>
    public void StallForTest()
    {
        PostThreadMessageW(_threadId, WM_APP_STALL_FOR_TEST, 0, 0);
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
                    case WM_APP_REMOVE_FOR_TEST:
                        UnhookWindowsHookEx(_hook);
                        _hook = 0;
                        break;
                    case WM_APP_STALL_FOR_TEST:
                        _keysToStall = KeysToStall;
                        break;
                    case WM_APP_END_SWITCH:
                        _rules.EndSwitch();
                        break;
                }
            }
        }
        finally
        {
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
        Send(check.Command);
        if (check.HookMissedAlt)
        {
            // The old one first: two hooks of OmniTab's at once would each see every key.
            // Removing a hook Windows already removed just fails.
            if (_hook != 0)
            {
                UnhookWindowsHookEx(_hook);
            }

            _hook = Install();
            _keysToStall = 0;
            _onReinstalled(_hook != 0);
        }
    }

    private nint OnKey(int nCode, nint wParam, nint lParam)
    {
        if (_keysToStall > 0)
        {
            // Windows has passed the key on by the time this returns, so it isn't handled.
            _keysToStall--;
            Thread.Sleep(StallMilliseconds);
            return CallNextHookEx(0, nCode, wParam, lParam);
        }

        if (nCode == HC_ACTION)
        {
            KBDLLHOOKSTRUCT key = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
            if ((key.flags & LLKHF_INJECTED) != 0 && key.dwExtraInfo == OwnInputMarker)
            {
                return CallNextHookEx(0, nCode, wParam, lParam);
            }

            // Shift's and Ctrl's state is up to date here; only the key being handled isn't.
            KeyResult result = _rules.OnKey(new KeyEvent(
                (int)key.vkCode,
                IsDown: (key.flags & LLKHF_UP) == 0,
                AltDown: (key.flags & LLKHF_ALTDOWN) != 0,
                ShiftDown: IsDown(VirtualKeys.Shift),
                CtrlDown: IsDown(VirtualKeys.Control)));
            Send(result.Command);
            if (result.Command is SwitchCommand.OpenForward or SwitchCommand.OpenBack)
            {
                SendHarmlessKey();
            }

            if (result.Swallow)
            {
                return 1;
            }
        }

        return CallNextHookEx(0, nCode, wParam, lParam);
    }

    // The swallowed Tab leaves the program in front seeing Alt go down and up with nothing
    // between, which opens its menu (Notepad shows its menu key letters). A harmless key
    // while Alt is held prevents that. It comes after the key being handled now, so before
    // Alt's release. Blocked without notice when the program in front runs as administrator,
    // but then the hook sees no keys there anyway. WindowSwitcher sends it too.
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

    private void Send(SwitchCommand command)
    {
        if (command != SwitchCommand.None)
        {
            _onCommand(command);
        }
    }

    private static bool IsDown(int virtualKey)
    {
        return GetAsyncKeyState(virtualKey) < 0;
    }
}
