using System.Runtime.InteropServices;
using static OmniTab.NativeMethods;

namespace OmniTab;

/// <summary>What became of a request to close a window.</summary>
internal enum CloseRequest
{
    /// <summary>Asked: the window closes when its program has handled it, or asks first ("Save changes?").</summary>
    Sent,

    /// <summary>The window runs as administrator, and Windows keeps OmniTab's messages from it (UIPI).</summary>
    Elevated,

    /// <summary>The window was already gone.</summary>
    Gone,

    /// <summary>Windows refused the message for another reason, with this error code.</summary>
    Failed,
}

/// <summary>Closes windows the way their title bar's X does.</summary>
internal static class WindowCloser
{
    /// <summary>
    /// Asks the window to close, as its title bar's X does (WM_SYSCOMMAND / SC_CLOSE): its
    /// program may still ask first, and nothing is ended by force. Posted, not sent, so a hung
    /// program can't block OmniTab.
    /// </summary>
    /// <param name="error">Windows' error code for <see cref="CloseRequest.Failed"/>; else 0.</param>
    public static CloseRequest Close(nint hwnd, out int error)
    {
        error = 0;
        if (PostMessageW(hwnd, WM_SYSCOMMAND, SC_CLOSE, 0))
        {
            return CloseRequest.Sent;
        }

        error = Marshal.GetLastPInvokeError();
        return !IsWindow(hwnd) ? CloseRequest.Gone
            : error == ERROR_ACCESS_DENIED ? CloseRequest.Elevated
            : CloseRequest.Failed;
    }

    /// <summary>
    /// Whether the window no longer gets a tile because it closed: destroyed, hidden (a program
    /// that goes on in the tray) or cloaked (a Store app).
    /// </summary>
    public static bool IsGone(nint hwnd)
    {
        return !IsWindow(hwnd)
            || !IsWindowVisible(hwnd)
            || (DwmGetWindowAttribute(hwnd, DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0);
    }
}
