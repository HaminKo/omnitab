using System;
using System.Windows.Interop;
using static OmniTab.NativeMethods;

namespace OmniTab;

/// <summary>
/// Reports display changes: a monitor plugged in or out, another resolution or another
/// primary (WM_DISPLAYCHANGE). Windows sends that message to top-level windows only, so this
/// is a hidden top-level window rather than a message-only one; it's never shown, so no window
/// list has it. Made on the app's thread, which calls back.
/// </summary>
internal sealed class DisplayWatcher : IDisposable
{
    private readonly Action _onChange;
    private readonly HwndSource _source;

    public DisplayWatcher(Action onChange)
    {
        _onChange = onChange;
        _source = new HwndSource(new HwndSourceParameters(GuiTestContract.DisplayWatcherTitle) { WindowStyle = 0 });
        _source.AddHook(WndProc);
    }

    public void Dispose()
    {
        _source.Dispose();
    }

    private nint WndProc(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
    {
        if (msg == WM_DISPLAYCHANGE)
        {
            _onChange();
        }

        return 0;
    }
}
