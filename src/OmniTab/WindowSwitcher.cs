using System;
using System.Diagnostics;
using System.Threading;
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
/// <param name="Milliseconds">How long the switch took, a wait for the restore included.</param>
/// <param name="Parts">
/// Each call's time in ms, in order (<see cref="PartTimes"/>), as a switch right after plugging
/// in a monitor took about 1.5 s (To do 13); empty when the window was closed.
/// </param>
internal readonly record struct SwitchResult(SwitchWay Way, bool WasMinimized, long Milliseconds, string Parts);

/// <summary>Brings a chosen window to the front.</summary>
internal static class WindowSwitcher
{
    // How long a window being restored from minimized may take to come to the front, and how
    // often it's checked meanwhile. Measured: 10 to 12 ms (docs/research/gui-testing.md).
    private const int RestoreWaitMilliseconds = 200;
    private const int RestoreCheckMilliseconds = 5;

    /// <summary>
    /// Restores the window if it's minimized and brings it to the front. Each way is tried
    /// only if the one before didn't work, so the console shows how often each is needed:
    /// SetForegroundWindow; then again after a harmless key press, as input from OmniTab
    /// may lift Windows' lock on changing the window in front; then with AttachThreadInput,
    /// last because it ties OmniTab's input to the program in front, so a hung program
    /// could freeze OmniTab (docs/decisions.md). While a minimized window is being restored, for
    /// a moment no window is in front, so the first SetForegroundWindow that says yes waits for
    /// it to come; only once, so a window that never comes costs one wait, not one per way.
    /// </summary>
    public static SwitchResult SwitchTo(nint window)
    {
        PartTimes parts = new();
        if (!IsWindow(window))
        {
            return new SwitchResult(SwitchWay.Closed, false, 0, "");
        }

        // SW_RESTORE gives a minimized window its size from before: maximized if it was.
        // The restore happens when the window's program gets to it, so it can't be checked here.
        bool minimized = IsIconic(window);
        bool wasMinimized = minimized && ShowWindowAsync(window, SW_RESTORE);
        bool waitForRestore = wasMinimized;
        parts.End(wasMinimized ? "restore" : minimized ? "restore refused" : "minimized check");

        bool BringToFront()
        {
            bool said = SetForegroundWindow(window);
            parts.End(said ? "SetForegroundWindow" : "SetForegroundWindow refused");
            if (!said)
            {
                return false;
            }

            bool wait = waitForRestore;
            waitForRestore = false;
            bool inFront = wait ? WaitUntilInFront(window) : IsInFront(window);
            parts.End(wait ? "wait" : "check");
            return inFront;
        }

        SwitchWay way;
        if (BringToFront())
        {
            way = SwitchWay.Direct;
        }
        else
        {
            KeyboardHook.SendHarmlessKey();
            parts.End("harmless key");
            way = BringToFront() ? SwitchWay.HarmlessKey
                : SwitchWithAttachedInput(BringToFront, parts) ? SwitchWay.AttachThreadInput
                : SwitchWay.Failed;
        }

        return new SwitchResult(way, wasMinimized, parts.Milliseconds, parts.ToString());
    }

    private static bool SwitchWithAttachedInput(Func<bool> bringToFront, PartTimes parts)
    {
        nint front = GetForegroundWindow();

        // Tied to a hung program's input, OmniTab could hang too.
        if (front != 0 && IsHungAppWindow(front))
        {
            parts.End("hung window in front");
            return false;
        }

        uint ownThread = GetCurrentThreadId();
        uint frontThread = GetWindowThreadProcessId(front, out _);

        // With no window in front (thread 0) or OmniTab's own in front there's nothing to attach to.
        bool attached = frontThread != 0 && frontThread != ownThread && AttachThreadInput(ownThread, frontThread, true);
        parts.End(attached ? "AttachThreadInput" : "nothing to attach to");
        try
        {
            return bringToFront();
        }
        finally
        {
            if (attached)
            {
                AttachThreadInput(ownThread, frontThread, false);
                parts.End("detach");
            }
        }
    }

    private static bool WaitUntilInFront(nint window)
    {
        Stopwatch waited = Stopwatch.StartNew();
        while (!IsInFront(window))
        {
            if (waited.ElapsedMilliseconds >= RestoreWaitMilliseconds)
            {
                return false;
            }

            Thread.Sleep(RestoreCheckMilliseconds);
        }

        return true;
    }

    // After SetForegroundWindow said yes: the window, or a window of its group, as a program
    // may hand the focus on to a dialog or to the window that owns it.
    private static bool IsInFront(nint window)
    {
        nint front = GetForegroundWindow();
        return front == window || (front != 0 && GetAncestor(front, GA_ROOTOWNER) == GetAncestor(window, GA_ROOTOWNER));
    }
}
