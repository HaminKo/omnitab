using System;
using System.Windows.Interop;
using static OmniTab.NativeMethods;

namespace OmniTab;

/// <summary>
/// Reports display changes: a monitor plugged in or out, another resolution or another
/// primary (WM_DISPLAYCHANGE); and work-area changes, as when the taskbar appears on a monitor
/// just connected (WM_SETTINGCHANGE with SPI_SETWORKAREA). Windows sends these to top-level
/// windows only, so this is a hidden top-level window rather than a message-only one; it's
/// never shown, so no window list has it. Made on the app's thread, which calls back.
/// </summary>
internal sealed class DisplayWatcher : IDisposable
{
    private readonly Action _onDisplayChange;
    private readonly Action _onWorkAreaChange;
    private readonly HwndSource _source;

    public DisplayWatcher(Action onDisplayChange, Action onWorkAreaChange)
    {
        _onDisplayChange = onDisplayChange;
        _onWorkAreaChange = onWorkAreaChange;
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
            _onDisplayChange();
        }
        else if (msg == WM_SETTINGCHANGE && wParam == SPI_SETWORKAREA)
        {
            _onWorkAreaChange();
        }

        return 0;
    }
}
