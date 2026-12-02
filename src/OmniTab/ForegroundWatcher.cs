using System;
using static OmniTab.NativeMethods;

namespace OmniTab;

/// <summary>
/// Reports each window that comes to the front (EVENT_SYSTEM_FOREGROUND). Windows calls
/// back on the thread that created this object, which needs a message loop.
/// </summary>
internal sealed class ForegroundWatcher : IDisposable
{
    // Kept in a field: Windows holds only a pointer to it, which the garbage collector
    // doesn't see.
    private readonly WinEventProc _callback;
    private nint _hook;

    public ForegroundWatcher(Action<nint> onForeground)
    {
        _callback = (_, _, hwnd, _, _, _, _) =>
        {
            if (hwnd != 0)
            {
                onForeground(hwnd);
            }
        };
        _hook = SetWinEventHook(
            EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND, 0, _callback, 0, 0, WINEVENT_OUTOFCONTEXT);
        if (_hook == 0)
        {
            throw new InvalidOperationException("SetWinEventHook for the foreground window failed.");
        }
    }

    public void Dispose()
    {
        if (_hook != 0)
        {
            UnhookWinEvent(_hook);
            _hook = 0;
        }
    }
}
