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

    /// <summary>
    /// SetForegroundWindow said yes, but after the wait no window was in front yet: the
    /// window's program hadn't taken the front, which it does when it gets to it.
    /// </summary>
    NotYetInFront,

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
/// <param name="Milliseconds">How long the switch took, the wait for the window included.</param>
/// <param name="Parts">
/// Each call's time in ms, in order (<see cref="PartTimes"/>), as a switch right after plugging
/// in a monitor took about 1.5 s (To do 13); empty when the window was closed.
/// </param>
internal readonly record struct SwitchResult(SwitchWay Way, bool WasMinimized, long Milliseconds, string Parts);

/// <summary>Brings a chosen window to the front.</summary>
internal static class WindowSwitcher
{
    /// <summary>
    /// How long a window may take to come to the front after SetForegroundWindow's first yes.
    /// Measured: a restore from minimized 10 to 12 ms (docs/research/gui-testing.md); other
    /// windows came within the harmless key presses once sent meanwhile, 2 to 82 ms
    /// (docs/research/alt-tab.md).
    /// </summary>
    public const int FrontWaitMilliseconds = 200;

    // How often the window in front is checked meanwhile.
    private const int FrontCheckMilliseconds = 5;

    /// <summary>
    /// Restores the window if it's minimized and brings it to the front. Each way is tried
    /// only if the one before didn't work, so the console shows how often each is needed:
    /// SetForegroundWindow; then again after a harmless key press, as input from OmniTab
    /// may lift Windows' lock on changing the window in front; then with AttachThreadInput,
    /// last because it ties OmniTab's input to the program in front, so a hung program
    /// could freeze OmniTab (docs/decisions.md). After a yes the window comes only when its
    /// program gets to it, and until then no window is in front (also while a minimized
    /// window is restored), so the first yes waits for it, up to
    /// <see cref="FrontWaitMilliseconds"/>; only once, so a window that never comes costs one
    /// wait, not one per way. If then still no window is in front, the switch ends there: the
    /// other ways wouldn't make the program come sooner, and right after a monitor was plugged
    /// in the harmless key press once took 1.2 s (To do 13).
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
        parts.End(wasMinimized ? "restore" : minimized ? "restore refused" : "minimized check");

        // The first yes was waited for.
        bool waited = false;

        bool BringToFront()
        {
            bool said = SetForegroundWindow(window);
            parts.End(said ? "SetForegroundWindow" : "SetForegroundWindow refused");
            if (!said)
            {
                return false;
            }

            bool wait = !waited;
            waited = true;
            bool inFront = wait ? WaitUntilInFront(window) : IsInFront(window);
            parts.End(wait ? "wait" : "check");
            return inFront;
        }

        // After a yes was waited for: the window's program hasn't taken the front yet, and no
        // other window has either. Also when the yes came only after the harmless key.
        bool NotYetTaken() => waited && GetForegroundWindow() == 0;

        SwitchWay way;
        if (BringToFront())
        {
            way = SwitchWay.Direct;
        }
        else if (NotYetTaken())
        {
            way = SwitchWay.NotYetInFront;
        }
        else
        {
            KeyboardHook.SendHarmlessKey();
            parts.End("harmless key");
            way = BringToFront() ? SwitchWay.HarmlessKey
                : NotYetTaken() ? SwitchWay.NotYetInFront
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
            if (waited.ElapsedMilliseconds >= FrontWaitMilliseconds)
            {
                return false;
            }

            Thread.Sleep(FrontCheckMilliseconds);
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
