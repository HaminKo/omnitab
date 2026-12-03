using System.Diagnostics;
using static OmniTab.NativeMethods;

namespace OmniTab;

/// <summary>How a switch went, the first way that worked.</summary>
internal enum SwitchWay
{
    /// <summary>SetForegroundWindow alone brought the window to the front.</summary>
    Direct,

    /// <summary>SetForegroundWindow after a harmless key press did.</summary>
    HarmlessKey,

    /// <summary>Only SetForegroundWindow with AttachThreadInput did.</summary>
    AttachThreadInput,

    /// <summary>The window isn't in front: every way failed, or the window in front hangs.</summary>
    Failed,

    /// <summary>The window was closed before the switch.</summary>
    Closed,
}

/// <param name="Way">The first way that worked.</param>
/// <param name="WasMinimized">The window was minimized, and its restore was started.</param>
/// <param name="Milliseconds">How long the switch took.</param>
internal readonly record struct SwitchResult(SwitchWay Way, bool WasMinimized, long Milliseconds);

/// <summary>Brings a chosen window to the front.</summary>
internal static class WindowSwitcher
{
    /// <summary>
    /// Restores the window if it's minimized and brings it to the front. Each way is tried
    /// only if the one before didn't work, so the console shows how often each is needed:
    /// SetForegroundWindow; then again after a harmless key press, as input from OmniTab
    /// may lift Windows' lock on changing the window in front; then with AttachThreadInput,
    /// last because it ties OmniTab's input to the program in front, so a hung program
    /// could freeze OmniTab (docs/decisions.md).
    /// </summary>
    public static SwitchResult SwitchTo(nint window)
    {
        Stopwatch timer = Stopwatch.StartNew();
        if (!IsWindow(window))
        {
            return new SwitchResult(SwitchWay.Closed, false, 0);
        }

        // SW_RESTORE gives a minimized window its size from before: maximized if it was.
        // The restore happens when the window's program gets to it, so it can't be checked here.
        bool wasMinimized = IsIconic(window) && ShowWindowAsync(window, SW_RESTORE);

        SwitchWay way;
        if (SetForegroundWindow(window) && IsInFront(window))
        {
            way = SwitchWay.Direct;
        }
        else
        {
            KeyboardHook.SendHarmlessKey();
            way = SetForegroundWindow(window) && IsInFront(window) ? SwitchWay.HarmlessKey
                : SwitchWithAttachedInput(window) ? SwitchWay.AttachThreadInput
                : SwitchWay.Failed;
        }

        return new SwitchResult(way, wasMinimized, timer.ElapsedMilliseconds);
    }

    private static bool SwitchWithAttachedInput(nint window)
    {
        nint front = GetForegroundWindow();

        // Tied to a hung program's input, OmniTab could hang too.
        if (front != 0 && IsHungAppWindow(front))
        {
            return false;
        }

        uint ownThread = GetCurrentThreadId();
        uint frontThread = GetWindowThreadProcessId(front, out _);

        // With no window in front (thread 0) or OmniTab's own in front there's nothing to attach to.
        bool attached = frontThread != 0 && frontThread != ownThread && AttachThreadInput(ownThread, frontThread, true);
        try
        {
            return SetForegroundWindow(window) && IsInFront(window);
        }
        finally
        {
            if (attached)
            {
                AttachThreadInput(ownThread, frontThread, false);
            }
        }
    }

    // After SetForegroundWindow said yes: the window, or a window of its group, as a program
    // may hand the focus on to a dialog or to the window that owns it.
    private static bool IsInFront(nint window)
    {
        nint front = GetForegroundWindow();
        return front == window || (front != 0 && GetAncestor(front, GA_ROOTOWNER) == GetAncestor(window, GA_ROOTOWNER));
    }
}
