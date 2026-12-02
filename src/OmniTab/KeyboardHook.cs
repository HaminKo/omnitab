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
/// nothing else: it decides with <see cref="KeyRules"/> and hands the commands on.
/// </summary>
internal sealed class KeyboardHook : IDisposable
{
    // How often Alt is checked (docs/decisions.md: twice a second).
    private const uint AltCheckMilliseconds = 500;

    private readonly KeyRules _rules = new();
    private readonly Action<SwitchCommand> _onCommand;

    // Kept in a field: Windows holds only a pointer to it, which the garbage collector
    // doesn't see.
    private readonly LowLevelKeyboardProc _callback;
    private readonly Thread _thread;
    private uint _threadId;
    private Exception? _startError;

    /// <param name="onCommand">Called on the hook's thread for each command; must return at once.</param>
    public KeyboardHook(Action<SwitchCommand> onCommand)
    {
        _onCommand = onCommand;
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

    private void Run(ManualResetEventSlim started)
    {
        _threadId = GetCurrentThreadId();

        // Creates the thread's message queue, so Dispose can post WM_QUIT to it.
        PeekMessageW(out _, 0, 0, 0, PM_NOREMOVE);

        nint hook = SetWindowsHookExW(WH_KEYBOARD_LL, _callback, GetModuleHandleW(null), 0);
        if (hook == 0)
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
            UnhookWindowsHookEx(hook);
            started.Set();
            return;
        }

        started.Set();
        try
        {
            // Windows calls the hook from inside GetMessageW. It returns 0 for WM_QUIT.
            while (GetMessageW(out MSG message, 0, 0, 0) > 0)
            {
                if (message.message == WM_TIMER)
                {
                    Send(_rules.OnAltCheck(IsDown(VirtualKeys.Alt)));
                }
            }
        }
        finally
        {
            KillTimer(0, timer);
            UnhookWindowsHookEx(hook);
        }
    }

    private nint OnKey(int nCode, nint wParam, nint lParam)
    {
        if (nCode == HC_ACTION)
        {
            KBDLLHOOKSTRUCT key = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);

            // Shift's and Ctrl's state is up to date here; only the key being handled isn't.
            KeyResult result = _rules.OnKey(new KeyEvent(
                (int)key.vkCode,
                IsDown: (key.flags & LLKHF_UP) == 0,
                AltDown: (key.flags & LLKHF_ALTDOWN) != 0,
                ShiftDown: IsDown(VirtualKeys.Shift),
                CtrlDown: IsDown(VirtualKeys.Control)));
            Send(result.Command);
            if (result.Swallow)
            {
                return 1;
            }
        }

        return CallNextHookEx(0, nCode, wParam, lParam);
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
