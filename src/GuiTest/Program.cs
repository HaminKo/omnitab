using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using OmniTab;
using OmniTab.Core;
using static GuiTest.Checks;
using static GuiTest.NativeMethods;

namespace GuiTest;

/// <summary>
/// The GUI test, <c>dotnet run --project src/GuiTest</c>: starts OmniTab's test copy beside
/// the user's, works its switcher over the test's own windows with posted commands, and
/// checks what it shows. Exit code 0 when every check passed, 1 at the first that failed.
/// With <c>-- screenshots [name]</c> it takes the screenshots instead (<see cref="Screenshots"/>).
/// </summary>
internal static class Program
{
    // The test copy's log line at the test's display change at which every monitor counts as new.
    private const string EveryMonitorNew = " The display changed (WM_DISPLAYCHANGE), every monitor counting as new (from the test).";

    // A command that changes nothing can't be waited for; this long is plenty for OmniTab
    // to have handled it (it takes a few milliseconds).
    private static readonly TimeSpan Settle = TimeSpan.FromMilliseconds(300);

    // Longer than OmniTab takes to show the switcher again after a display change (300 ms,
    // then the 100 ms delay), with Settle to spare.
    private static readonly TimeSpan ReopenWait = TimeSpan.FromMilliseconds(700);

    // tools/make-icons.ps1's colours: OmniTab's icon, and the tray's while paused.
    private static readonly Color IconBlue = Color.FromArgb(0, 103, 192);
    private static readonly Color IconGrey = Color.FromArgb(128, 128, 128);

    private static int Main(string[] args)
    {
        // Per-monitor aware, as OmniTab is: window rectangles, the monitors and UI Automation
        // all in physical pixels.
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        bool screenshots = args.Length > 0 && args[0] == "screenshots";
        List<string> names = !screenshots ? [] : args.Length > 1 ? [.. args[1..].Distinct()] : [.. Screenshots.Names];
        if ((args.Length > 0 && !screenshots) || names.Any(name => !Screenshots.Names.Contains(name)))
        {
            Console.WriteLine("Usage: dotnet run --project src/GuiTest");
            Console.WriteLine($"   or: dotnet run --project src/GuiTest -- screenshots [{string.Join(" | ", Screenshots.Names)}]");
            return 1;
        }

        if (TestedApp.IsRunning())
        {
            Console.WriteLine("OmniTab's GUI test copy is already running: another GUI test runs, or one just ended. Try again in a moment.");
            return 1;
        }

        // After a switch the test gives the front back to the window in front now; with none it
        // can't, and a check would fail. The screenshots switch to no window.
        if (!screenshots && GetForegroundWindow() == 0)
        {
            Console.WriteLine("No window is in front, so the test couldn't give the front back after a switch. Click a window, then run the test again.");
            return 1;
        }

        Stopwatch watch = Stopwatch.StartNew();
        using TestWindows windows = new(screenshots ? Screenshots.BackdropAreas(names) : []);

        // So the test copy starts with the defaults, whatever an earlier run left.
        TestedApp.DeleteSettingsFile();
        TestedApp.DeleteRegistryKey();
        string windowsStartup = TestedApp.WindowsStartupValues();
        TestedApp app = new();
        try
        {
            WaitUntil("OmniTab's test copy starts and takes commands", () => app.CommandWindow() != 0, app.State, 10);
            if (screenshots)
            {
                Screenshots.Take(app, windows, names);
                Console.WriteLine($"Saved {names.Count} screenshot{(names.Count == 1 ? "" : "s")} in {watch.Elapsed.TotalSeconds:0.0} s, in {Screenshots.Folder}.");
                return 0;
            }

            Icons();
            PanelsMadeAtStart(app);
            OpenMoveAndCancel(app);
            OpenBackward(app);
            DisplayChange(app);
            SearchByTyping(app, windows);
            ReadAgainAfterChange(app);
            SwitchWithAlt(app, windows);
            ClickMinimized(app, windows);
            SwitchToBusyProgram(app, windows);
            CloseWithDelete(app, windows);
            CloseWithX(app, windows);
            ActiveMonitorOnly(app, windows);
            OnlyWindowsOnThisMonitor(app, windows);
            Look(app);
            LookFromTheMenu(app);
            TheMenu(app);
            TheSettingsWindow(app);
            SettingFromTheMenu(app);
            StartWithWindows(app);
            PauseAndGoOn(app);
            ExitFromMenu(app);
            app.Dispose();
            app = new TestedApp();
            SettingReadAtStart(app);
            Check(
                TestedApp.WindowsStartupValues() == windowsStartup,
                "Windows' own Start with Windows for OmniTab is as it was before the test",
                $"before: {windowsStartup}; now: {TestedApp.WindowsStartupValues()}");
            Console.WriteLine($"Passed: {Passed} checks in {watch.Elapsed.TotalSeconds:0.0} s.");
            return 0;
        }
        catch (Exception failed)
        {
            // Anything else is a failure too, e.g. a tile gone while a message was put together.
            Console.WriteLine(failed is CheckFailed ? $"FAIL  {failed.Message}" : $"FAIL  {failed}");

            // Ended first, so its last lines have all arrived.
            app.Stop();
            Console.WriteLine("OmniTab's test copy, its last lines:");
            foreach (string line in app.LastLines)
            {
                Console.WriteLine($"      {line}");
            }

            return 1;
        }
        finally
        {
            app.Dispose();
            TestedApp.DeleteRegistryKey();
        }
    }

    // The log says how long each part of making a panel took, at start too, as the time to
    // compare with when a monitor was just plugged in (To do 13). Checked first, as later lines
    // push these out of the last lines kept.
    private static void PanelsMadeAtStart(TestedApp app)
    {
        int monitors = Screen.AllScreens.Length;

        // The lines right after the start's, one per monitor.
        List<string> Made() => app.LastLines
            .SkipWhile(line => !line.StartsWith($"Panels made at start: {monitors} in ", StringComparison.Ordinal))
            .Skip(1)
            .Take(monitors)
            .Where(line => line.StartsWith("      New:  ", StringComparison.Ordinal))
            .ToList();
        WaitUntil(
            $"the test copy logs its {monitors} panels made at start, each with how long making it took",
            () => Made().Count == monitors,
            () => $"no line \"Panels made at start: {monitors} in ...\" followed by {monitors} \"New:\" lines");
        foreach (string line in Made())
        {
            Check(
                line.Contains(" ms (window ", StringComparison.Ordinal) && line.Contains(", handle ", StringComparison.Ordinal)
                    && line.Contains(", styles and DWM ", StringComparison.Ordinal) && line.Contains(", moved to its monitor ", StringComparison.Ordinal),
                "and each part's time",
                line);
        }

        // Made after the panels, for a monitor plugged in later (To do 13).
        string Spare() => app.LastLines.FirstOrDefault(line => line.Contains(" Spare panel made in ", StringComparison.Ordinal)) ?? "";
        WaitUntil(
            "and a spare panel for a monitor plugged in later",
            () => Spare().Length > 0 && app.Spares().Count == 1,
            () => $"{(Spare().Length > 0 ? Spare() : "no line \"... Spare panel made in ...\"")}; {app.Spares().Count} spare windows");
        Check(
            Spare().Contains(" ms (window ", StringComparison.Ordinal) && Spare().Contains(", handle ", StringComparison.Ordinal)
                && Spare().Contains(", styles and DWM ", StringComparison.Ordinal),
            "with each part's time",
            Spare());
        Check(app.Spares() is [nint spare] && !IsWindowVisible(spare), "and it's hidden", app.State());
    }

    private static void OpenMoveAndCancel(TestedApp app)
    {
        app.Send(SwitchCommand.OpenForward);
        WaitUntil("Alt+Tab shows the switcher", app.IsSwitcherShown, app.State);
        List<TileView> tiles = WaitForTiles(app);
        CheckEveryMonitor(app, tiles);
        CheckSelected(app, 0, "the first tile is selected, as the window in front (the user's) has no tile");

        int last = tiles.Count - 1;
        MoveAndCheck(app, SwitchCommand.Forward, 1, "Tab selects the next tile");
        MoveAndCheck(app, SwitchCommand.Back, 0, "Shift+Tab selects the one before");
        MoveAndCheck(app, SwitchCommand.Back, last, "Shift+Tab on the first tile selects the last");
        MoveAndCheck(app, SwitchCommand.Forward, 0, "Tab on the last tile selects the first");
        MoveByRows(app);

        app.Send(SwitchCommand.Cancel);
        WaitUntil("Esc hides the switcher", () => !app.IsSwitcherShown(), app.State);
        CheckFrontNotTaken(app, "Esc leaves the window in front as it was");

        app.Send(SwitchCommand.Forward);
        Thread.Sleep(Settle);
        Check(!app.IsSwitcherShown(), "Tab after Esc doesn't show the switcher again", app.State());
    }

    private static void OpenBackward(TestedApp app)
    {
        app.Send(SwitchCommand.OpenBack);
        WaitUntil("Alt+Shift+Tab shows the switcher", app.IsSwitcherShown, app.State);
        List<TileView> tiles = WaitForTiles(app);
        CheckSelected(app, tiles.Count - 1, "Alt+Shift+Tab selects the last tile");
        app.Send(SwitchCommand.Cancel);
        WaitUntil("Esc hides it", () => !app.IsSwitcherShown(), app.State);
        CheckFrontNotTaken(app, "the test's windows never came to the front");
    }

    // A display change that leaves the monitors as the open switcher has them leaves it open:
    // an Alt+Tab right after a plug-in can find the new monitor before the change comes (To do
    // 13). A monitor plugged in or out hides it, and it shows again on every monitor with the
    // same tile selected (300 ms after the change, then its 100 ms delay), a new monitor's panel
    // the spare one. Esc meanwhile ends the switch: it doesn't show again.
    // The display changes are fake ones, with the monitors as they are; at the test's own
    // message the test copy counts every monitor as new.
    private static void DisplayChange(TestedApp app)
    {
        const string displayChanged = " The display changed (WM_DISPLAYCHANGE).";
        app.Send(SwitchCommand.OpenForward);
        WaitUntil("Alt+Tab shows the switcher", app.IsSwitcherShown, app.State);
        MoveAndCheck(app, SwitchCommand.Forward, 1, "Tab selects tile 2");
        List<nint> panels = app.Switchers();
        app.SendDisplayChange();
        WaitUntil(
            "a display change with the monitors as the switcher has them: the test copy logs that it stays open",
            () => LineAfter(app, displayChanged, " it stays open.").Length > 0,
            () => $"no line \"... it stays open.\" after \"...{displayChanged}\"");
        Check(
            app.ShownSwitchers().Order().SequenceEqual(panels.Order()),
            "and it shows still, the same panel windows",
            $"before: {string.Join(", ", panels.Select(hwnd => $"{hwnd:X}"))}; {app.State()}");
        CheckSelected(app, 1, "still with tile 2 selected");

        nint spare = app.Spares().FirstOrDefault();
        app.SendNewMonitorsChange();
        WaitUntil(
            "the test copy logs a display change with every monitor new",
            () => app.LastLines.Any(line => line.EndsWith(EveryMonitorNew, StringComparison.Ordinal)),
            () => $"no line \"...{EveryMonitorNew}\"");
        WaitUntil("that display change hides it", () => !app.IsSwitcherShown(), app.State);

        // The log's split of the time, for a slow Alt+Tab after plugging in a monitor (To do 11).
        // Waited for at once, as the lines after it may push it out of the last lines kept.
        string Again() => app.LastLines.LastOrDefault(line => line.Contains(" Again after the display change: ", StringComparison.Ordinal)) ?? "";
        WaitUntil(
            "it's laid out again, with its time split into its parts in the log",
            () => Again().Contains(" top-level windows read in ", StringComparison.Ordinal)
                && Again().Contains(" monitors in ", StringComparison.Ordinal) && Again().Contains(" in all)", StringComparison.Ordinal),
            () => Again().Length > 0 ? Again() : "no line \"--- ... Again after the display change: ...\"");
        WaitUntil("and it shows again", app.IsSwitcherShown, app.State);
        CheckEveryMonitor(app, WaitForTiles(app));
        CheckSelected(app, 1, "still with tile 2 selected");
        Check(
            app.ShownSwitchers().All(panel => TestedApp.SearchOf(panel) == null),
            "and no search line, as nothing was typed",
            Panels(app));
        Check(
            spare != 0 && app.Switchers().Contains(spare) && app.Spares().Count == 0,
            "one of the new panels is the spare one",
            $"the spare was {spare:X}; panels now: {string.Join(", ", app.Switchers().Select(hwnd => $"{hwnd:X}"))}; {app.Spares().Count} spare windows");
        Check(
            LineAfter(app, EveryMonitorNew, "; the spare panel, moved there in ").Length > 0,
            "and the log says so",
            "no line \"      New:  ...; the spare panel, moved there in ...\"");
        app.Send(SwitchCommand.Cancel);
        WaitUntil("Esc hides it", () => !app.IsSwitcherShown(), app.State);

        // Handled in the order posted, so the change comes first.
        app.Send(SwitchCommand.OpenForward);
        WaitUntil("Alt+Tab shows it", app.IsSwitcherShown, app.State);
        app.SendNewMonitorsChange();
        app.Send(SwitchCommand.Cancel);
        Thread.Sleep(ReopenWait);
        Check(!app.IsSwitcherShown(), "Esc right after a display change: it doesn't show again", app.State());
        CheckFrontNotTaken(app, "and no window was switched to");

        // With the switcher closed, the new panels are made 1 s after that change; waited for,
        // so the next steps start with the panels they keep.
        WaitUntil(
            "and the monitors are read again 1 s later, every one new",
            () => LineAfter(app, EveryMonitorNew, " Monitors read again ").Contains(": they differed, ", StringComparison.Ordinal),
            () => $"after \"...{EveryMonitorNew}\": {LineAfter(app, EveryMonitorNew, " Monitors read again ")}");
    }

    // Typing while switching leaves, on every panel, the tiles whose title holds the text, or
    // their program's name (To do 15: the test windows' program is GuiTest.exe); Backspace takes
    // a character back; a text nothing matches has every panel say "No windows
    // match". The first match is selected, or the second when the first is the window in front.
    // Enter switches to the selected match, the next Alt+Tab starts without a search, and a
    // display change that shows the switcher again keeps it (To do 14). From the first key every
    // panel shows the search line, until the switch ends, also with the text erased; a long text
    // is cut at its start (step B). The commands are posted as the hook sends them: one Type
    // command each key, in lower case; once typed, Enter rather than Alt's release, which the
    // hook no longer reports then, and its cancel when another window came to the front (step C;
    // the hook's own rules are unit-tested). Here, before ReadAgainAfterChange, which waits for
    // the spare panel the display change used.
    private static void SearchByTyping(TestedApp app, TestWindows windows)
    {
        app.Send(SwitchCommand.OpenForward);
        WaitUntil("Alt+Tab shows the switcher", app.IsSwitcherShown, app.State);
        WaitForTiles(app);
        List<string> all = Titles(app);
        WaitUntil(
            "the Alt+Tab's log lines name each tile's program, which the search finds too: \"(GuiTest)\" at the end (To do 15)",
            () => app.LastLines.Any(line => line.Contains(TestWindows.TitleOf(1), StringComparison.Ordinal) && line.EndsWith("GuiTest)", StringComparison.Ordinal)),
            () => "no tile line for test window 1 ends with \"GuiTest)\"");
        Check(
            app.ShownSwitchers().All(panel => TestedApp.SearchOf(panel) == null),
            "before a key is typed, no panel shows the search line",
            Panels(app));

        app.Type("window 4");
        WaitForTitlesOnEvery(app, [TestWindows.TitleOf(4)], "typing \"window 4\" leaves only test window 4's tile");
        WaitForSearchOnEvery(app, "window 4", "and every panel shows the line \"Search: window 4\"");
        CheckSelected(app, 0, "and selects it");
        WaitForSearchLine(app, "window 4", "the test copy logs the search");

        app.Send(SwitchCommand.Erase);
        List<string> holdingWindow = all.Where(title => title.Contains("window ", StringComparison.OrdinalIgnoreCase)).ToList();
        WaitForTitlesOnEvery(app, holdingWindow, "Backspace leaves \"window \": the tiles whose title holds it, in the same order");
        CheckSelected(app, 0, "the first is selected, as the window in front (the user's) has no tile");

        app.Type("x");
        WaitUntil(
            "\"window x\" matches nothing: every panel shows no tiles and says \"No windows match\"",
            () => app.ShownSwitchers() is { Count: > 0 } shown && shown.Count == Screen.AllScreens.Length
                && shown.All(panel => app.Tiles(panel).Count == 0 && TestedApp.SaysNoMatch(panel)),
            () => Panels(app));
        WaitForSearchOnEvery(app, "window x", "with the search line above it");

        // One Backspace more than the text has: nothing to take back then.
        for (int i = 0; i <= "window x".Length; i++)
        {
            app.Send(SwitchCommand.Erase);
        }

        // All five test windows' titles may hold "window ", so the tiles alone can't tell it's empty.
        WaitForSearchLine(app, "", "Backspace until the search is empty: the test copy logs it");
        WaitForTitlesOnEvery(app, all, "every tile again");
        CheckSelected(app, 0, "the first selected again");
        WaitForSearchOnEvery(app, "", "the search line stays, empty, as a key was typed in this switch");
        Thread.Sleep(Settle);
        Check(
            app.LastLines.Count(line => line.StartsWith("Search \"\": ", StringComparison.Ordinal)) == 1,
            "Backspace once more, with nothing to take back, does nothing",
            "it logged a search again");

        // No test window's title holds "guitest", but their program's file name does (To do 15).
        app.Type("guitest");
        WaitForSearchOnEvery(app, "guitest", "typing \"guitest\" shows it on the search line");
        WaitForTitlesOnEvery(app, all, "the test program's name, which no title holds, leaves every tile");
        WaitForSearchLine(app, "guitest", "the test copy logs the search");
        for (int i = 0; i < "guitest".Length; i++)
        {
            app.Send(SwitchCommand.Erase);
        }

        WaitForSearchOnEvery(app, "", "Backspace empties the search again");

        app.Type("2");
        WaitForTitlesOnEvery(app, [TestWindows.TitleOf(2)], "typing \"2\" leaves test window 2's tile");
        nint front = GetForegroundWindow();
        app.Send(SwitchCommand.Enter);
        WaitUntil("Enter hides the switcher", () => !app.IsSwitcherShown(), app.State);
        WaitForFront(app, windows.Handles[1], "and brings test window 2, the match, to the front");
        SwitchLine(app, "Enter", 2);

        app.Send(SwitchCommand.OpenForward);
        WaitUntil("the next Alt+Tab shows the switcher", app.IsSwitcherShown, app.State);
        List<TileView> tiles = WaitForTiles(app);
        Check(tiles[0].Title == TestWindows.TitleOf(2), "without a search, test window 2 first, as the window in front", app.State());
        Check(
            app.ShownSwitchers().All(panel => TestedApp.SearchOf(panel) == null),
            "and no search line",
            Panels(app));

        // Moved away first, so a search that starts the selection anew shows: "window" may
        // match every tile, test window 2's first.
        MoveAndCheck(app, SwitchCommand.Forward, 2, "Tab selects tile 3");
        app.Type("window");
        WaitForSearchLine(app, "window", "typing \"window\": the test copy logs the search");
        CheckSelected(app, 1, "the selection starts anew on the second match, as the first, test window 2, is in front");

        app.Type(" 4");
        WaitForTitlesOnEvery(app, [TestWindows.TitleOf(4)], "\" 4\" more leaves only test window 4's tile");
        app.SendNewMonitorsChange();
        WaitUntil("a display change with every monitor new hides the switcher", () => !app.IsSwitcherShown(), app.State);
        WaitUntil("it shows again", app.IsSwitcherShown, app.State);
        WaitForTitlesOnEvery(app, [TestWindows.TitleOf(4)], "with the search kept: still only test window 4's tile");
        CheckSelected(app, 0, "selected");
        WaitForSearchOnEvery(app, "window 4", "and the search line");
        app.Send(SwitchCommand.Cancel);
        WaitUntil("Esc hides it", () => !app.IsSwitcherShown(), app.State);
        GiveFrontBack(app, front);

        // Waited for, as at the end of DisplayChange, so the next steps start with the panels
        // they keep. Unchanged by then: showing again brought the panels up to date.
        WaitUntil(
            "the monitors are read again 1 s after the display change, with the switcher closed",
            () => LineAfter(app, EveryMonitorNew, " Monitors read again ").Length > 0,
            () => $"no line \"... Monitors read again ...\" after \"...{EveryMonitorNew}\"");

        // In a switch of its own, after that wait: its log line per key would push the display
        // change's out of the test's last lines. It matches no window, and is far longer than the
        // line has room for on a "No windows match" panel: 360 px at 100 % less the label. (A
        // tile panel's line is wider than any test window's title.)
        const string whole = "window and more text than the line at the top has room for";
        app.Send(SwitchCommand.OpenForward);
        WaitUntil("Alt+Tab shows the switcher", app.IsSwitcherShown, app.State);
        app.Type(whole);
        WaitUntil(
            "a long text is cut at its start on every panel: \"…\" and the end of what was typed",
            () => app.ShownSwitchers() is { Count: > 0 } shown && shown.Count == Screen.AllScreens.Length
                && shown.All(panel => TestedApp.SearchOf(panel) is string text
                    && text.Length > 1 && text.Length < whole.Length && text[0] == '\u2026' && whole.EndsWith(text[1..], StringComparison.Ordinal)),
            () => Panels(app));
        app.Send(SwitchCommand.CancelFrontChanged);
        WaitUntil("another window coming to the front hides it", () => !app.IsSwitcherShown(), app.State);
        WaitUntil(
            "the test copy logs it as cancelled",
            () => app.LastLines.Any(line => line.EndsWith(" Another window came to the front: cancelled.", StringComparison.Ordinal)),
            () => "no line \"... Another window came to the front: cancelled.\"");
        CheckFrontNotTaken(app, "and switches to no window");
    }

    // Every panel shows, one per monitor, each with the search line showing this text.
    private static void WaitForSearchOnEvery(TestedApp app, string text, string what)
    {
        WaitUntil(
            $"{what}, on every panel",
            () => app.ShownSwitchers() is { Count: > 0 } shown && shown.Count == Screen.AllScreens.Length
                && shown.All(panel => TestedApp.SearchOf(panel) == text),
            () => $"expected the search \"{text}\"; {Panels(app)}");
    }

    // The test copy's log line for a search with this text, after a key typed or Backspace.
    private static void WaitForSearchLine(TestedApp app, string text, string what)
    {
        string prefix = $"Search \"{text}\": ";
        WaitUntil(
            what,
            () => app.LastLines.Any(line => line.StartsWith(prefix, StringComparison.Ordinal)),
            () => $"no line \"{prefix}...\"");
    }

    // Every panel shows, one per monitor, each with tiles of these titles, in this order.
    private static void WaitForTitlesOnEvery(TestedApp app, List<string> expected, string what)
    {
        WaitUntil(
            $"{what}, on every panel",
            () => app.ShownSwitchers() is { Count: > 0 } shown && shown.Count == Screen.AllScreens.Length
                && shown.All(panel => app.Tiles(panel).Select(tile => tile.Title).SequenceEqual(expected)),
            () => $"expected {string.Join(", ", expected.Select(title => $"\"{title}\""))}; {Panels(app)}");
    }

    // The first line holding this text after the last line ending with this one; "" for none.
    private static string LineAfter(TestedApp app, string ending, string text)
    {
        List<string> lines = app.LastLines.ToList();
        int at = lines.FindLastIndex(line => line.EndsWith(ending, StringComparison.Ordinal));
        return at < 0 ? "" : lines.Skip(at + 1).FirstOrDefault(line => line.Contains(text, StringComparison.Ordinal)) ?? "";
    }

    // With the switcher closed, a display or work-area change has the monitors read again 1 s
    // later, and the panels brought up to date only if they differ, so the next Alt+Tab doesn't
    // (To do 11). The changes are fake ones, with the monitors as they are: the panels stay.
    // The spare panel a new monitor took in DisplayChange or SearchByTyping is made again 2 s after the last
    // change in the test copy (10 s in the user's), with the switcher closed (To do 13).
    private static void ReadAgainAfterChange(TestedApp app)
    {
        ReadAgainAfter(app, app.SendDisplayChange, " The display changed (WM_DISPLAYCHANGE).", "a display change");
        ReadAgainAfter(app, app.SendWorkAreaChange, " The work area changed (WM_SETTINGCHANGE, SPI_SETWORKAREA).", "a work-area change");
        WaitUntil(
            "a new spare panel is made 2 s after the last change",
            () => app.Spares().Count == 1,
            () => $"{app.Spares().Count} spare windows; {app.State()}");
        Check(app.Spares() is [nint spare] && !IsWindowVisible(spare), "and it's hidden", app.State());
    }

    private static void ReadAgainAfter(TestedApp app, Action send, string changed, string change)
    {
        List<nint> panels = app.Switchers();

        // Only lines logged after this change: an earlier change's "read again" line may come
        // meanwhile, but before this change's line. Each has its time in ms, so none repeats.
        HashSet<string> before = [.. app.LastLines];
        send();
        string ReadAgain()
        {
            List<string> lines = app.LastLines.Where(line => !before.Contains(line)).ToList();
            int at = lines.FindIndex(line => line.EndsWith(changed, StringComparison.Ordinal));
            return at < 0 ? "" : lines.Skip(at + 1).FirstOrDefault(line => line.Contains(" Monitors read again ", StringComparison.Ordinal)) ?? "";
        }

        WaitUntil(
            $"with the switcher closed, {change} has the monitors read again about 1 s later",
            () => ReadAgain().Length > 0,
            () => $"no line \"... Monitors read again ...\" after \"...{changed}\"");
        Check(ReadAgain().Contains(": unchanged, the panels kept (", StringComparison.Ordinal), "and the panels kept, as the monitors are the same", ReadAgain());
        Check(
            app.Switchers().Order().SequenceEqual(panels.Order()),
            "the same panel windows as before",
            $"before: {string.Join(", ", panels.Select(hwnd => $"{hwnd:X}"))}; now: {string.Join(", ", app.Switchers().Select(hwnd => $"{hwnd:X}"))}");
        Check(!app.IsSwitcherShown(), "and none shows", app.State());
    }

    // Releasing Alt switches to the selected tile's window; the next Alt+Tab has that window
    // first, as the window in front, and starts on the second tile. SetForegroundWindow's yes
    // is waited for, without the harmless key press OmniTab once sent while the window's
    // program was still taking the front (To do 13).
    private static void SwitchWithAlt(TestedApp app, TestWindows windows)
    {
        const int number = 2;
        nint front = GetForegroundWindow();
        BringToFront(app, windows, number);
        string logged = SwitchLine(app, "Alt released", number);
        Check(
            logged.Contains(": SetForegroundWindow worked (", StringComparison.Ordinal)
                || (logged.Contains(": worked after a harmless key press (", StringComparison.Ordinal) && Refused(logged)),
            $"logged as worked, with a harmless key press only after a refusal: {Outcome(logged)}",
            logged);

        app.Send(SwitchCommand.OpenForward);
        WaitUntil("the next Alt+Tab shows the switcher", app.IsSwitcherShown, app.State);
        List<TileView> tiles = WaitForTiles(app);
        Check(tiles[0].Title == TestWindows.TitleOf(number), $"its first tile is test window {number}, the window in front", app.State());
        CheckSelected(app, 1, "it starts on the second tile");
        app.Send(SwitchCommand.Cancel);
        WaitUntil("Esc hides it", () => !app.IsSwitcherShown(), app.State);
        GiveFrontBack(app, front);
    }

    // Alt+Tab, Tab to test window n's tile and release Alt: that window comes to the front.
    // beforeRelease: done with the tile selected, just before Alt's release.
    private static void BringToFront(TestedApp app, TestWindows windows, int number, Action? beforeRelease = null)
    {
        app.Send(SwitchCommand.OpenForward);
        WaitUntil("Alt+Tab shows the switcher again", app.IsSwitcherShown, app.State);
        List<TileView> tiles = WaitForTiles(app);
        int target = TileOf(app, tiles, number);
        WaitUntil("one tile is selected", () => SelectedIndex(app) >= 0, app.State);
        int presses = (target - SelectedIndex(app) + tiles.Count) % tiles.Count;
        for (int i = 0; i < presses; i++)
        {
            app.Send(SwitchCommand.Forward);
        }

        CheckSelected(app, target, $"Tab selects test window {number}'s tile");
        beforeRelease?.Invoke();
        app.Send(SwitchCommand.Switch);
        WaitUntil("releasing Alt hides the switcher", () => !app.IsSwitcherShown(), app.State);
        WaitForFront(app, windows.Handles[number - 1], $"and brings test window {number} to the front");
    }

    // The test copy's log line for its last switch to test window n, once it's there. Only the
    // log shows which way worked.
    private static string SwitchLine(TestedApp app, string cause, int number)
    {
        // After its clock time.
        string prefix = $" {cause}: switch to {TestWindows.TitleOf(number)} ";
        string Logged() => app.LastLines.LastOrDefault(line => line.Contains(prefix, StringComparison.Ordinal)) ?? "";
        WaitUntil("the test copy logs the switch", () => Logged().Length > 0, () => "no line \"..." + prefix + "...\"");
        return Logged();
    }

    // A switch line's result and times, after the window's class.
    private static string Outcome(string logged)
    {
        return logged[(logged.IndexOf("]: ", StringComparison.Ordinal) + 3)..];
    }

    // Windows refused the switch's first SetForegroundWindow, as it does for the test copy
    // (no real Alt press) when the owner has just typed (measured 2026-12-10): the harmless key
    // press then has its use.
    private static bool Refused(string logged)
    {
        return logged.Contains(", SetForegroundWindow refused ", StringComparison.Ordinal);
    }

    // Right after a monitor was plugged in, a program took more than a second to take the front
    // after SetForegroundWindow's yes, and the harmless key press OmniTab then sent took 1.2 s
    // (To do 13). A busy program here: OmniTab waits 200 ms, finds no window in front, and ends
    // the switch without that press; the window comes once its program is free. Busy for 1 s
    // from before Alt's release, so the hidden panels and the wait (214 ms measured) fit well.
    private static void SwitchToBusyProgram(TestedApp app, TestWindows windows)
    {
        const int number = 5;
        nint front = GetForegroundWindow();
        BringToFront(app, windows, number, () => windows.KeepBusy(TimeSpan.FromSeconds(1)));
        string logged = SwitchLine(app, "Alt released", number);
        Check(
            logged.Contains(": SetForegroundWindow said yes, but no window was in front after ", StringComparison.Ordinal)
                && (!logged.Contains("harmless key", StringComparison.Ordinal) || Refused(logged)),
            $"while its program was busy: logged as said yes, no window in front, with a harmless key press only after a refusal: {Outcome(logged)}",
            logged);
        GiveFrontBack(app, front);
    }

    // A click on a tile switches to its window and restores it from minimized.
    private static void ClickMinimized(TestedApp app, TestWindows windows)
    {
        const int number = 4;
        nint window = windows.Handles[number - 1];
        ShowWindowAsync(window, SW_SHOWMINNOACTIVE);
        WaitUntil($"test window {number} is minimized", () => IsIconic(window), () => "it isn't");

        nint front = GetForegroundWindow();
        app.Send(SwitchCommand.OpenForward);
        WaitUntil("Alt+Tab shows the switcher with a minimized window", app.IsSwitcherShown, app.State);
        List<TileView> tiles = WaitForTiles(app);
        app.Click(TileOf(app, tiles, number));
        WaitUntil($"a click on test window {number}'s tile hides the switcher", () => !app.IsSwitcherShown(), app.State);
        WaitForFront(app, window, $"and brings test window {number} to the front");
        WaitUntil("and restores it from minimized", () => !IsIconic(window), () => "it's still minimized");

        // While the restore runs no window is in front for a moment, which OmniTab once took
        // for a failure (To do 10).
        string logged = SwitchLine(app, "Click", number);
        Check(
            logged.Contains("worked", StringComparison.Ordinal) && !logged.Contains("AttachThreadInput", StringComparison.Ordinal),
            $"as worked, without AttachThreadInput: {Outcome(logged)}",
            logged);

        // Each call's time, for a slow switch (To do 13): the restore, SetForegroundWindow (perhaps
        // refused first, then after a harmless key press) and the wait for the window.
        Check(
            logged.Contains(" ms: restore ", StringComparison.Ordinal) && logged.Contains(", SetForegroundWindow ", StringComparison.Ordinal)
                && logged.Contains(", wait ", StringComparison.Ordinal),
            "with each call's time",
            logged);
        GiveFrontBack(app, front);
    }

    // Delete closes the selected tile's window, as its title bar's X does, and the switcher
    // stays open with the selection in the same place. Test window 6, opened for this, has a
    // dialog, which has its group's tile: Delete closes only the dialog, and window 6 takes the
    // tile, still selected; Delete again closes window 6, and the tile after it takes its place.
    // Test window 7 refuses to close, as a program does after "Save changes?" and Cancel: its
    // tile stays. Each opened alone, so no other window comes between window 6 and its dialog.
    // Delete before the switcher shows closes nothing: no tile was seen selected.
    private static void CloseWithDelete(TestedApp app, TestWindows windows)
    {
        // Handled in the order posted, both well before the switcher shows (100 ms).
        app.Send(SwitchCommand.OpenForward);
        app.Send(SwitchCommand.CloseWindow);
        WaitUntil(
            "Delete right after Alt+Tab, before the switcher shows, closes nothing",
            () => app.LastLines.Any(line => line.StartsWith("Delete before the switcher showed", StringComparison.Ordinal)),
            () => "no line \"Delete before the switcher showed...\"");
        Thread.Sleep(Settle);
        Check(windows.Handles.All(IsWindow), "every test window is still open", "one closed");
        app.Send(SwitchCommand.Cancel);
        WaitUntil("Esc hides the switcher", () => !app.IsSwitcherShown(), app.State);

        // Made active on its own thread, so it has its group's tile; that took the front in one
        // run of two, which the test gives back.
        nint front = GetForegroundWindow();
        (nint six, nint dialog) = windows.OpenMore(6, withDialog: true, refusesClose: false);
        if (GetForegroundWindow() != front)
        {
            Console.WriteLine("note  test window 6's dialog took the front when it opened");
            GiveFrontBack(app, front);
        }

        List<string> before = OpenWithOneMore(app, "test window 6 with its dialog");
        int at = SelectTitle(app, before, TestWindows.DialogTitleOf(6));
        app.Send(SwitchCommand.CloseWindow);
        WaitUntil("Delete closes test window 6's dialog", () => !IsWindow(dialog), app.State);
        List<string> withSix = [.. before];
        withSix[at] = TestWindows.TitleOf(6);
        WaitForTitles(app, withSix, "test window 6 takes the dialog's tile");
        CheckSelected(app, at, "it's selected, and the switcher stays open");
        Check(IsWindow(six), "test window 6 is still open", app.State());

        app.Send(SwitchCommand.CloseWindow);
        WaitUntil("Delete again closes test window 6", () => !IsWindow(six), app.State);
        List<string> without = withSix.Where((_, index) => index != at).ToList();
        WaitForTitles(app, without, "its tile goes");
        CheckSelected(
            app,
            Math.Min(at, without.Count - 1),
            at < without.Count ? "the tile after it takes its place, selected" : "it was the last tile: the new last is selected");
        app.Send(SwitchCommand.Cancel);
        WaitUntil("Esc hides the switcher", () => !app.IsSwitcherShown(), app.State);

        (nint seven, _) = windows.OpenMore(7, withDialog: false, refusesClose: true);
        before = OpenWithOneMore(app, "test window 7");
        at = SelectTitle(app, before, TestWindows.TitleOf(7));
        app.Send(SwitchCommand.CloseWindow);
        string asked = $"Delete: close {TestWindows.TitleOf(7)} ";
        WaitUntil(
            "the test copy asks test window 7 to close",
            () => app.LastLines.Any(line => line.StartsWith(asked, StringComparison.Ordinal) && line.EndsWith("asked it to close", StringComparison.Ordinal)),
            () => $"no line \"{asked}...: asked it to close\"");
        Thread.Sleep(Settle);
        Check(IsWindow(seven) && IsWindowVisible(seven), "test window 7 refuses and stays open", "it closed");
        Check(Titles(app).SequenceEqual(before) && SelectedIndex(app) == at, "its tile stays, selected", app.State());
        app.Send(SwitchCommand.Cancel);
        WaitUntil("Esc hides the switcher", () => !app.IsSwitcherShown(), app.State);
        CheckFrontNotTaken(app, "closing windows left the window in front as it was");
        windows.CloseMore();
    }

    // A click on a tile's X closes its window as Delete does, also when that tile isn't
    // selected: the switcher stays open, the tile goes, and the selection keeps its window.
    // Test window 8 is opened for this.
    private static void CloseWithX(TestedApp app, TestWindows windows)
    {
        (nint eight, _) = windows.OpenMore(8, withDialog: false, refusesClose: false);
        List<string> before = OpenWithOneMore(app, "test window 8");
        int at = before.IndexOf(TestWindows.TitleOf(8));
        Check(at >= 0, "test window 8 has a tile", app.State());
        WaitUntil("one tile is selected", () => SelectedIndex(app) >= 0, app.State);
        if (SelectedIndex(app) == at)
        {
            MoveAndCheck(app, SwitchCommand.Forward, (at + 1) % before.Count, "Tab selects another tile than test window 8's");
        }

        string selected = before[SelectedIndex(app)];
        app.ClickClose(at);
        WaitUntil("a click on its tile's X closes test window 8", () => !IsWindow(eight), app.State);
        List<string> without = before.Where((_, index) => index != at).ToList();
        WaitForTitles(app, without, "its tile goes, and the switcher stays open");
        CheckSelected(app, without.IndexOf(selected), $"\"{selected}\" is still selected");
        app.Send(SwitchCommand.Cancel);
        WaitUntil("Esc hides the switcher", () => !app.IsSwitcherShown(), app.State);
        CheckFrontNotTaken(app, "the click on the X left the window in front as it was");
        windows.CloseMore();
    }

    // Alt+Tab with one test window more than the five: their tiles' titles.
    private static List<string> OpenWithOneMore(TestedApp app, string what)
    {
        app.Send(SwitchCommand.OpenForward);
        WaitUntil($"Alt+Tab shows the switcher, with a tile for {what}", () => app.Tiles().Count == TestWindows.Count + 1, app.State);
        return Titles(app);
    }

    // Tab until the tile with this title is selected: its place.
    private static int SelectTitle(TestedApp app, List<string> titles, string title)
    {
        int target = titles.IndexOf(title);
        Check(target >= 0, $"\"{title}\" has a tile", app.State());
        WaitUntil("one tile is selected", () => SelectedIndex(app) >= 0, app.State);
        int presses = (target - SelectedIndex(app) + titles.Count) % titles.Count;
        for (int i = 0; i < presses; i++)
        {
            app.Send(SwitchCommand.Forward);
        }

        CheckSelected(app, target, $"Tab selects \"{title}\"");
        return target;
    }

    private static List<string> Titles(TestedApp app)
    {
        return app.Tiles().Select(tile => tile.Title).ToList();
    }

    private static void WaitForTitles(TestedApp app, List<string> expected, string what)
    {
        WaitUntil(what, () => Titles(app).SequenceEqual(expected), () => $"expected {string.Join(", ", expected.Select(title => $"\"{title}\""))}; {app.State()}");
    }

    // Active monitor only: one panel, on the mouse's monitor or on the monitor of the window in
    // front. The test window in front is moved off-screen next to another monitor than the
    // mouse's, so the two aren't confused. A check fails when the user moves the mouse to
    // another monitor between the Alt+Tab and the check: run it again.
    private static void ActiveMonitorOnly(TestedApp app, TestWindows windows)
    {
        app.Send(new Settings { Monitors = MonitorMode.Active });
        OpenOnOneMonitor(app, MouseScreen, "with the active monitor the mouse's, Alt+Tab shows one panel, on the mouse's monitor");

        Settings foreground = new() { Monitors = MonitorMode.Active, ActiveMonitor = ActiveMonitorMode.Foreground };
        app.Send(foreground);
        OpenOnOneMonitor(app, MouseScreen, "with it the window in front's, and that (the user's) without a tile: one panel, on the mouse's monitor");

        const int number = 1;
        Screen mouse = MouseScreen();
        Screen target = Screen.AllScreens.FirstOrDefault(screen => screen.DeviceName != mouse.DeviceName) ?? mouse;
        Check(
            windows.MoveNextTo(number, target, out Point before, out string tried),
            $"test window {number} moves off-screen next to {Where(target)}",
            $"no side of that monitor has room off-screen: {tried}");
        nint front = GetForegroundWindow();
        BringToFront(app, windows, number);
        OpenOnOneMonitor(app, () => target, $"with test window {number} in front: one panel, on {Where(target)}");
        if (target.DeviceName == mouse.DeviceName)
        {
            Console.WriteLine("note  one monitor: this check can't tell the window in front's monitor from the mouse's");
        }

        GiveFrontBack(app, front);
        windows.MoveTo(number, before);
        app.Send(new Settings());
    }

    // The window filter, opened with the own-windows hotkey (Alt+` by default): each monitor's
    // panel lists only the windows on that monitor, and only the panel on the mouse's monitor
    // shows a selection, which the keys move within that panel's own tiles; the all-windows
    // hotkey (Alt+Tab) still lists every window. Test windows 1 and 2 go off-screen next to the mouse's monitor, the
    // others next to a second one, so a third stays empty. A check fails when the user moves
    // the mouse to another monitor meanwhile: run it again.
    private static void OnlyWindowsOnThisMonitor(TestedApp app, TestWindows windows)
    {
        Screen mouse = MouseScreen();
        Screen other = Screen.AllScreens.FirstOrDefault(screen => screen.DeviceName != mouse.DeviceName) ?? mouse;
        Dictionary<string, List<int>> expected = Screen.AllScreens.ToDictionary(screen => screen.DeviceName, _ => new List<int>());
        List<Point> places = [];
        for (int number = 1; number <= TestWindows.Count; number++)
        {
            Screen next = number <= 2 ? mouse : other;
            Check(
                windows.MoveNextTo(number, next, out Point before, out string tried),
                $"test window {number} moves off-screen next to {Where(next)}",
                $"no side of that monitor has room off-screen: {tried}");
            places.Add(before);
            expected[next.DeviceName].Add(number);
        }

        Check(
            Screen.FromHandle(windows.DialogHandle).DeviceName == other.DeviceName,
            $"test window {TestWindows.WithDialog}'s dialog moves with it",
            $"Windows counts it as on {Where(Screen.FromHandle(windows.DialogHandle))}");
        if (other.DeviceName == mouse.DeviceName)
        {
            Console.WriteLine("note  one monitor: its panel lists every test window, and no panel is empty");
        }
        else if (Screen.AllScreens.Length == 2)
        {
            Console.WriteLine("note  two monitors: no panel is empty, so \"No windows on this monitor\" isn't checked");
        }

        app.Send(SwitchCommand.OpenFilteredForward);
        WaitUntil(
            $"with the window filter, Alt+` shows a panel on each of the {Screen.AllScreens.Length} monitors",
            () => app.ShownSwitchers().Count == Screen.AllScreens.Length,
            () => Panels(app));
        foreach (Screen screen in Screen.AllScreens)
        {
            nint panel = app.SwitcherOn(screen);
            List<int> own = expected[screen.DeviceName];
            if (own.Count == 0)
            {
                WaitUntil(
                    $"the panel on {Where(screen)} has no tiles and says \"No windows on this monitor\"",
                    () => app.Tiles(panel).Count == 0 && TestedApp.SaysNoWindows(panel),
                    () => Panels(app));
            }
            else
            {
                WaitUntil(
                    $"the panel on {Where(screen)} lists only test windows {string.Join(", ", own)}",
                    () => NumbersOn(app, panel).SequenceEqual(own),
                    () => Panels(app));
            }
        }

        // The window in front is the user's, which has no tile.
        nint mousePanel = app.SwitcherOn(mouse);
        int count = expected[mouse.DeviceName].Count;
        CheckOnlySelected(app, mousePanel, 0, "only the panel on the mouse's monitor shows a selection, on its first tile");
        for (int step = 1; step <= count; step++)
        {
            app.Send(SwitchCommand.Forward);
            CheckOnlySelected(
                app,
                mousePanel,
                step % count,
                step < count ? $"Tab selects its tile {step + 1}" : "Tab on its last tile selects its first: the keys stay within its own tiles");
        }

        app.Send(SwitchCommand.Forward);
        CheckOnlySelected(app, mousePanel, 1, "Tab selects its second tile");
        string title = app.Tiles(mousePanel)[1].Title;
        nint target = title == TestWindows.DialogTitle ? windows.DialogHandle : windows.Handles[NumberOf(title) - 1];
        nint front = GetForegroundWindow();
        app.Send(SwitchCommand.Switch);
        WaitUntil("releasing Alt hides the switcher", () => !app.IsSwitcherShown(), app.State);
        WaitForFront(app, target, $"and brings that tile's window, \"{title}\", to the front");
        GiveFrontBack(app, front);

        List<int> mouseOwn = expected[mouse.DeviceName];
        app.Send(new Settings { Monitors = MonitorMode.Active });
        app.Send(SwitchCommand.OpenFilteredForward);
        WaitUntil(
            $"with one panel, on the mouse's monitor, and the filter: Alt+` shows it there with only test windows {string.Join(", ", mouseOwn)}",
            () => app.ShownSwitchers() is [nint panel] && TestedApp.ScreenOf(panel)?.DeviceName == mouse.DeviceName
                && NumbersOn(app, panel).SequenceEqual(mouseOwn),
            () => Panels(app));
        Check(app.ShownSwitchers().Count == 1, "and no other panel", Panels(app));
        app.Send(SwitchCommand.Cancel);
        WaitUntil("Esc hides it", () => !app.IsSwitcherShown(), app.State);
        app.Send(SwitchCommand.OpenBack);
        WaitUntil(
            "Alt+Shift+Tab there shows every test window: the filter comes from the hotkey",
            () => app.ShownSwitchers() is [nint panel] && NumbersOn(app, panel).Distinct().SequenceEqual(Enumerable.Range(1, TestWindows.Count)),
            () => Panels(app));
        app.Send(SwitchCommand.Cancel);
        WaitUntil("Esc hides it", () => !app.IsSwitcherShown(), app.State);

        for (int number = 1; number <= TestWindows.Count; number++)
        {
            windows.MoveTo(number, places[number - 1]);
        }

        app.Send(new Settings());
    }

    // A setting from the menu: saved in the test copy's own settings file, and used from the
    // next Alt+Tab on. Its ticks aren't checked: the test copy's menu doesn't open.
    // The look's settings: a solid panel is light or dark as set, or as Windows' mode when it
    // follows Windows; a blurred one has Windows' acrylic. Whether the acrylic shows is for the
    // "blurred" screenshot: what's behind the panel here is the user's.
    private static void Look(TestedApp app)
    {
        PanelColour(app, new Settings { Background = PanelBackground.Solid, Colours = PanelColours.Light }, light: true, "with a solid background in light colours, the panel is light");
        PanelColour(app, new Settings { Background = PanelBackground.Solid, Colours = PanelColours.Dark }, light: false, "in dark colours, dark");
        bool windowsLight = WindowsUsesLightMode();
        PanelColour(
            app,
            new Settings { Background = PanelBackground.Solid },
            windowsLight,
            $"following Windows, {(windowsLight ? "light" : "dark")} as Windows' mode is");

        app.Send(new Settings { Background = PanelBackground.Blurred });
        app.Send(SwitchCommand.OpenForward);
        WaitUntil("with a blurred background, Alt+Tab shows the switcher", app.IsSwitcherShown, app.State);
        int backdrop = 0;
        WaitUntil(
            "the panel has Windows' acrylic as its backdrop",
            () => DwmGetWindowAttribute(app.ShownPanel(), DWMWA_SYSTEMBACKDROP_TYPE, out backdrop, sizeof(int)) == 0 && backdrop == DWMSBT_TRANSIENTWINDOW,
            () => $"backdrop type {backdrop}");
        app.Send(SwitchCommand.Cancel);
        WaitUntil("Esc hides it", () => !app.IsSwitcherShown(), app.State);
        app.Send(new Settings());
    }

    // Opens the switcher with these settings, and checks the colour in the primary monitor's
    // panel, in its padding, where only its background shows.
    private static void PanelColour(TestedApp app, Settings settings, bool light, string what)
    {
        app.Send(settings);
        app.Send(SwitchCommand.OpenForward);
        WaitUntil($"\"{settings.Describe()}\": Alt+Tab shows the switcher", app.IsSwitcherShown, app.State);
        int brightness = -1;
        WaitUntil(
            what,
            () =>
            {
                brightness = PaddingBrightness(app.ShownPanel());
                return light ? brightness > 200 : brightness is >= 0 and < 60;
            },
            () => $"brightness {brightness} of 255 at the panel's left edge");
        app.Send(SwitchCommand.Cancel);
        WaitUntil("Esc hides it", () => !app.IsSwitcherShown(), app.State);
    }

    // The screen's brightness, 0 to 255, 8 px inside the panel's left edge half-way down: in
    // its padding (16 DIP), past DWM's 1 px border. -1 when the panel is gone.
    private static int PaddingBrightness(nint panel)
    {
        return GetWindowRect(panel, out RECT rect) ? BrightnessAt(rect.Left + 8, (rect.Top + rect.Bottom) / 2) : -1;
    }

    // The screen's brightness at this point, 0 to 255.
    private static int BrightnessAt(int x, int y)
    {
        using Bitmap pixel = new(1, 1);
        using (Graphics graphics = Graphics.FromImage(pixel))
        {
            graphics.CopyFromScreen(x, y, 0, 0, new Size(1, 1));
        }

        Color colour = pixel.GetPixel(0, 0);
        return (colour.R + colour.G + colour.B) / 3;
    }

    // Windows' mode, the taskbar's, which OmniTab follows: read here on its own, as the user's
    // setting, never changed.
    private static bool WindowsUsesLightMode()
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return key?.GetValue("SystemUsesLightTheme") is int value && value != 0;
    }

    // OmniTab's icon on its exe, as Explorer reads it, and the tray's two built into it (the
    // test copy shows no tray icon), at the tray's 24 px at 150 %.
    private static void Icons()
    {
        using Icon? exeIcon = Icon.ExtractAssociatedIcon(TestedApp.ExePath);
        // Windows' plain program icon for an exe without one: only the colours tell them apart.
        Check(exeIcon != null, "Windows reads an icon for OmniTab.exe", TestedApp.ExePath);
        CheckIcon(exeIcon, IconBlue, "OmniTab.exe's icon is OmniTab's: white tiles on blue");
        foreach ((string name, Color colour, string what) in new[] { ("OmniTab.ico", IconBlue, "blue"), ("OmniTab-paused.ico", IconGrey, "grey while paused") })
        {
            using Stream? stream = typeof(GuiTestContract).Assembly.GetManifestResourceStream(name);
            Check(stream != null, $"{name} is built into OmniTab", string.Join(", ", typeof(GuiTestContract).Assembly.GetManifestResourceNames()));
            using Icon trayIcon = new(stream, 24, 24);
            Check(trayIcon.Width == 24, $"{name} has a 24 px size", $"{trayIcon.Width} px");
            CheckIcon(trayIcon, colour, $"the tray's icon, {what}");
        }
    }

    // White in the middle tile, the colour above it (tools/make-icons.ps1's drawing).
    private static void CheckIcon(Icon icon, Color colour, string what)
    {
        using Bitmap picture = icon.ToBitmap();
        int size = picture.Width;
        Color middle = picture.GetPixel(size / 2, size / 2);
        Color above = picture.GetPixel(size / 2, size * 7 / 32);
        Check(
            middle.ToArgb() == Color.White.ToArgb() && above.ToArgb() == colour.ToArgb(),
            what,
            $"at {size} px, {middle} in the middle and {above} above it");
    }

    // The Look submenu's items save the look in the test copy's settings file; the defaults
    // are clicked back, for the steps after.
    private static void LookFromTheMenu(TestedApp app)
    {
        ClickSetting(app, TrayMenuItem.BackgroundBlurred);
        ClickSetting(app, TrayMenuItem.ColoursLight);
        WaitUntil(
            "the Look submenu's Blurred and Light are saved",
            () => TestedApp.SavedSettings() is { Background: PanelBackground.Blurred, Colours: PanelColours.Light },
            () => $"the file holds {TestedApp.SavedSettings()?.ToJson() ?? "no settings"}");
        ClickSetting(app, TrayMenuItem.BackgroundSeeThrough);
        ClickSetting(app, TrayMenuItem.ColoursFollowWindows);
        WaitUntil(
            "and See-through and Follow Windows, the defaults",
            () => TestedApp.SavedSettings() == new Settings(),
            () => $"the file holds {TestedApp.SavedSettings()?.ToJson() ?? "no settings"}");
    }

    // The menu, as a click on the tray icon opens it (here at a point: the test copy has no
    // icon): its ticks show the settings, a click keeps it open with the tick moved, its
    // colours follow the Look submenu's Colours at once, and it closes. The real clicks and
    // keys on it are on the user's checklist.
    private static void TheMenu(TestedApp app)
    {
        Point at = MenuPoint();
        app.ShowMenu(MenuShow.Open, at);
        WaitUntil("the menu opens", () => app.MenuItems().ContainsKey("Exit"), () => $"{app.MenuWindows().Count} menu windows; {app.State()}");
        CheckMenuPlace(app, at, below: true, "right of and below the point it's opened at");
        CheckMenu(
            app,
            "its ticks show the settings: Every monitor, the mouse's monitor (greyed out, with the front window's), nothing else in the main menu",
            ticked: ["Every monitor", "The mouse's monitor"],
            greyedOut: ["The mouse's monitor", "The front window's monitor"]);

        ClickSetting(app, TrayMenuItem.ActiveMonitorOnly);
        CheckMenu(
            app,
            "a click on \"The active monitor only\" keeps the menu open, with the tick moved and the active monitor's items no longer greyed out",
            ticked: ["The active monitor only", "The mouse's monitor"],
            greyedOut: []);

        bool windowsLight = WindowsUsesLightMode();
        MenuColour(app, windowsLight, $"its colours follow Windows: {(windowsLight ? "light" : "dark")}, as Windows' mode is");
        ClickSetting(app, TrayMenuItem.ColoursLight);
        MenuColour(app, light: true, "the Look submenu's Light turns the open menu light");
        ClickSetting(app, TrayMenuItem.ColoursDark);
        MenuColour(app, light: false, "and Dark turns it dark");
        ClickSetting(app, TrayMenuItem.ColoursFollowWindows);
        ClickSetting(app, TrayMenuItem.EveryMonitor);
        WaitUntil(
            "Follow Windows and Every monitor save the defaults again",
            () => TestedApp.SavedSettings() == new Settings(),
            () => $"the file holds {TestedApp.SavedSettings()?.ToJson() ?? "no settings"}");

        app.ShowMenu(MenuShow.Close, at);
        WaitUntil("the menu closes", () => app.MenuWindows().Count == 0, () => $"{app.MenuWindows().Count} menu windows");

        // As a click on the tray icon opens it: at the right end of the taskbar, below the work area.
        Screen primary = Screen.PrimaryScreen ?? throw new InvalidOperationException("There's no primary monitor.");
        Point tray = new(primary.WorkingArea.Right - 10, Math.Min(primary.WorkingArea.Bottom + 20, primary.Bounds.Bottom - 1));
        app.ShowMenu(MenuShow.Open, tray);
        WaitUntil("the menu opens at the taskbar's right end", () => app.MenuItems().ContainsKey("Exit"), () => $"{app.MenuWindows().Count} menu windows");
        CheckMenuPlace(app, tray, below: false, "left of the point and above the taskbar, inside the work area");
        app.ShowMenu(MenuShow.Close, tray);
        WaitUntil("the menu closes", () => app.MenuWindows().Count == 0, () => $"{app.MenuWindows().Count} menu windows");
        CheckFrontNotTaken(app, "the window in front is still the same");
    }

    // The open menu's window: inside the primary monitor's work area, and right of and below
    // the point or left of and above it, its box's corner at the point (the window starts up
    // to 40 px further out, with its room for the shadow); above the taskbar, its bottom at
    // the work area's, when the point is below the work area.
    private static void CheckMenuPlace(TestedApp app, Point at, bool below, string what)
    {
        Rectangle area = (Screen.PrimaryScreen ?? throw new InvalidOperationException("There's no primary monitor.")).WorkingArea;
        List<nint> windows = app.MenuWindows();
        RECT rect = default;
        bool found = windows.Count == 1 && GetWindowRect(windows[0], out rect);
        Rectangle menu = Rectangle.FromLTRB(rect.Left, rect.Top, rect.Right, rect.Bottom);

        // A pixel to spare: WPF rounds its units to pixels.
        bool placed = below
            ? menu.Left > at.X - 40 && menu.Left <= at.X && menu.Top > at.Y - 40 && menu.Top <= at.Y
            : menu.Right >= at.X && menu.Right < at.X + 40 && (at.Y < area.Bottom ? menu.Bottom >= at.Y && menu.Bottom < at.Y + 40 : Math.Abs(menu.Bottom - area.Bottom) <= 1);
        Check(
            found && placed && Rectangle.Inflate(area, 1, 1).Contains(menu),
            what,
            found ? $"the menu's window {menu}, the point {at}, the work area {area}" : $"{windows.Count} menu windows");
    }

    /// <summary>
    /// Where the test opens the menu: the primary monitor's work area, a quarter in from the
    /// left and a sixth down, so the menu and its submenu fit below and right of it, away from
    /// the switcher in the middle.
    /// </summary>
    internal static Point MenuPoint()
    {
        Rectangle area = (Screen.PrimaryScreen ?? throw new InvalidOperationException("There's no primary monitor.")).WorkingArea;
        return new Point(area.Left + (area.Width / 4), area.Top + (area.Height / 6));
    }

    // The main menu's items: these ticked and the others not, these greyed out and the others not.
    private static void CheckMenu(TestedApp app, string what, string[] ticked, string[] greyedOut)
    {
        string[] main =
        [
            "Settings...", "Every monitor", "The active monitor only", "The mouse's monitor", "The front window's monitor",
            "Start with Windows", "Pause OmniTab", "Exit",
        ];
        Dictionary<string, MenuItemView> items = [];
        WaitUntil(
            what,
            () =>
            {
                items = app.MenuItems();
                return main.All(name => items.TryGetValue(name, out MenuItemView? item)
                    && item.IsTicked == ticked.Contains(name)
                    && item.IsEnabled != greyedOut.Contains(name));
            },
            () => items.Count == 0
                ? "the menu isn't open"
                : string.Join("; ", main.Select(name => items.TryGetValue(name, out MenuItemView? item)
                    ? $"{name}{(item.IsTicked ? " (ticked)" : "")}{(item.IsEnabled ? "" : " (greyed out)")}"
                    : $"{name} (missing)")));
    }

    // The open menu's background, light or dark: in Exit's margin, 2 px inside its right
    // edge half-way down, where the menu's background shows even when Exit is highlighted.
    private static void MenuColour(TestedApp app, bool light, string what)
    {
        int brightness = -1;
        WaitUntil(
            what,
            () =>
            {
                brightness = app.MenuItems().TryGetValue("Exit", out MenuItemView? exit)
                    ? BrightnessAt((int)exit.Bounds.Right - 2, (int)(exit.Bounds.Top + (exit.Bounds.Height / 2)))
                    : -1;
                return light ? brightness > 200 : brightness is >= 0 and < 60;
            },
            () => $"brightness {brightness} of 255 in the menu");
    }

    // Clicks a setting in the menu and waits until the test copy has saved it, so the settings
    // file is read only after: a read while the copy moves its new file in makes that save
    // fail (measured: docs/research/gui-testing.md).
    private static void ClickSetting(TestedApp app, TrayMenuItem item)
    {
        int before = app.SettingsHandled;
        app.Click(item);
        WaitUntil($"the menu's {item} is used and saved", () => app.SettingsHandled > before, app.State);
    }

    // The settings window, as the menu's "Settings..." opens it: centred on the mouse's
    // monitor, without taking the front in the test copy. Its controls show the settings; a
    // pick in it is used and saved, shows in the menu and in the next Alt+Tab; a click in the
    // menu shows in it; Start with Windows from it; opened again, it's still one window; it
    // closes. Real clicks, Esc and its look are on the user's checklist and in the screenshots.
    private static void TheSettingsWindow(TestedApp app)
    {
        string[] defaults = ["Every monitor", "The mouse's monitor", "See-through", "Follow Windows"];
        string[] activeMonitor = ["The mouse's monitor", "The front window's monitor"];
        app.Click(TrayMenuItem.Settings);
        WaitUntil("the menu's Settings... opens the settings window", () => app.SettingsWindow() != 0, app.State);
        CheckCentred(app.SettingsWindow());
        CheckFrontNotTaken(app, "it doesn't take the front in the test copy");
        CheckSettingsWindow(
            app,
            "its controls show the settings: Every monitor, the mouse's monitor (greyed out, with the front window's), See-through, Follow Windows, nothing ticked",
            on: defaults,
            greyedOut: activeMonitor);

        PickSetting(app, "The active monitor only");
        WaitUntil(
            "a pick of \"The active monitor only\" in it is saved in the test copy's settings file",
            () => TestedApp.SavedSettings()?.Monitors == MonitorMode.Active,
            () => $"the file holds {TestedApp.SavedSettings()?.ToJson() ?? "no settings"}");
        CheckSettingsWindow(
            app,
            "the window shows it, the active monitor's choices no longer greyed out",
            on: ["The active monitor only", "The mouse's monitor", "See-through", "Follow Windows"],
            greyedOut: []);
        OpenOnOneMonitor(app, MouseScreen, "and Alt+Tab shows one panel, on the mouse's monitor");

        Point at = MenuPoint();
        app.ShowMenu(MenuShow.Open, at);
        WaitUntil("the menu opens beside it", () => app.MenuItems().ContainsKey("Exit"), () => $"{app.MenuWindows().Count} menu windows; {app.State()}");
        CheckMenu(app, "the menu's ticks show the window's pick", ticked: ["The active monitor only", "The mouse's monitor"], greyedOut: []);
        ClickSetting(app, TrayMenuItem.EveryMonitor);
        CheckSettingsWindow(app, "the menu's Every monitor shows in the open window at once", on: defaults, greyedOut: activeMonitor);
        app.ShowMenu(MenuShow.Close, at);
        WaitUntil("the menu closes", () => app.MenuWindows().Count == 0, () => $"{app.MenuWindows().Count} menu windows");

        TheHotkeysInTheSettingsWindow(app);

        PickSetting(app, "Light");
        WaitUntil(
            "a pick of Light is saved",
            () => TestedApp.SavedSettings() is { Colours: PanelColours.Light },
            () => $"the file holds {TestedApp.SavedSettings()?.ToJson() ?? "no settings"}");
        PickSetting(app, "Follow Windows");
        WaitUntil(
            "Follow Windows again: the defaults are saved",
            () => TestedApp.SavedSettings() == new Settings(),
            () => $"the file holds {TestedApp.SavedSettings()?.ToJson() ?? "no settings"}");

        // In the test copy's own registry key, never Windows'.
        app.PickInSettings("Start with Windows");
        WaitUntil("its Start with Windows writes the test copy's Run value", () => TestedApp.Autostart.IsOn, () => $"the Run value is {TestedApp.RunValue() ?? "none"}");
        CheckSettingsWindow(app, "and shows it ticked", on: [.. defaults, "Start with Windows"], greyedOut: activeMonitor);
        app.PickInSettings("Start with Windows");
        WaitUntil("unticked, it deletes the Run value", () => TestedApp.RunValue() == null, () => $"the Run value is {TestedApp.RunValue()}");

        app.Click(TrayMenuItem.Settings);
        Thread.Sleep(Settle);
        Check(app.SettingsWindows().Count == 1, "Settings... again while it's open: still one window", $"{app.SettingsWindows().Count} settings windows");
        app.CloseSettings();
        WaitUntil("its close button closes it", () => app.SettingsWindows().Count == 0, () => $"{app.SettingsWindows().Count} settings windows");
        CheckFrontNotTaken(app, "the window in front is still the same");
    }

    // The hotkeys' lists in the settings window: they show the keys, a pick is saved, the other
    // hotkey's key swaps with it, Off turns one off; the last picks put the defaults back.
    private static void TheHotkeysInTheSettingsWindow(TestedApp app)
    {
        const string all = "All windows hotkey";
        const string own = "Own windows hotkey";
        CheckHotkeys(app, "the settings window's lists show Tab for all windows and ` for each monitor's own", "Tab", "`");

        PickHotkey(app, all, "`");
        WaitUntil(
            "all windows picked with `: saved with the two keys swapped",
            () => TestedApp.SavedSettings() is { AllWindowsKey: Hotkey.Backtick, OwnWindowsKey: Hotkey.Tab },
            () => $"the file holds {TestedApp.SavedSettings()?.ToJson() ?? "no settings"}");
        CheckHotkeys(app, "and the lists show the swap", "`", "Tab");

        PickHotkey(app, own, "Off");
        WaitUntil(
            "each monitor's own picked Off: saved as none, the other key as it was",
            () => TestedApp.SavedSettings() is { AllWindowsKey: Hotkey.Backtick, OwnWindowsKey: Hotkey.None },
            () => $"the file holds {TestedApp.SavedSettings()?.ToJson() ?? "no settings"}");
        CheckHotkeys(app, "and its list shows Off", "`", "Off");

        PickHotkey(app, all, "Tab");
        PickHotkey(app, own, "`");
        WaitUntil(
            "Tab and ` picked again: the defaults are saved",
            () => TestedApp.SavedSettings() == new Settings(),
            () => $"the file holds {TestedApp.SavedSettings()?.ToJson() ?? "no settings"}");
        CheckHotkeys(app, "and the lists show them", "Tab", "`");
    }

    // A pick in a hotkey's list, waited for until the test copy has saved it, as PickSetting does.
    private static void PickHotkey(TestedApp app, string list, string key)
    {
        int before = app.SettingsHandled;
        app.PickHotkey(list, key);
        WaitUntil($"the settings window's \"{list}\" picked with {key} is used and saved", () => app.SettingsHandled > before, app.State);
    }

    private static void CheckHotkeys(TestedApp app, string what, string allKey, string ownKey)
    {
        Dictionary<string, string> keys = [];
        WaitUntil(
            what,
            () =>
            {
                keys = app.SettingsHotkeys();
                return keys.GetValueOrDefault("All windows hotkey") == allKey && keys.GetValueOrDefault("Own windows hotkey") == ownKey;
            },
            () => keys.Count == 0 ? "the settings window has no lists" : string.Join("; ", keys.Select(pair => $"{pair.Key}: {pair.Value}")));
    }

    // A pick or a tick in the settings window, waited for until the test copy has saved it,
    // as ClickSetting does for the menu.
    private static void PickSetting(TestedApp app, string name)
    {
        int before = app.SettingsHandled;
        app.PickInSettings(name);
        WaitUntil($"the settings window's \"{name}\" is used and saved", () => app.SettingsHandled > before, app.State);
    }

    // The settings window's controls: these picked or ticked and the others not, these greyed
    // out and the others not.
    private static void CheckSettingsWindow(TestedApp app, string what, string[] on, string[] greyedOut)
    {
        string[] all =
        [
            "Every monitor", "The active monitor only", "The mouse's monitor", "The front window's monitor",
            "See-through", "Blurred", "Solid", "Follow Windows", "Dark", "Light",
            "Start with Windows",
        ];
        Dictionary<string, ControlView> controls = [];
        WaitUntil(
            what,
            () =>
            {
                controls = app.SettingsControls();
                return controls.Count == all.Length
                    && all.All(name => controls.TryGetValue(name, out ControlView? control)
                        && control.IsOn == on.Contains(name)
                        && control.IsEnabled != greyedOut.Contains(name));
            },
            () => controls.Count == 0
                ? "the settings window isn't open"
                : string.Join("; ", controls.Select(pair => $"{pair.Key}{(pair.Value.IsOn ? " (on)" : "")}{(pair.Value.IsEnabled ? "" : " (greyed out)")}")));
    }

    // WPF centres the window on the mouse's monitor's work area. On a monitor at another scale
    // than the primary's it centres it at the primary's scale and then resizes it there, so a
    // few percent off; the mouse moved meanwhile fails it.
    private static void CheckCentred(nint window)
    {
        Screen mouse = MouseScreen();
        Rectangle area = mouse.WorkingArea;
        bool found = GetWindowRect(window, out RECT rect);
        Point middle = new((rect.Left + rect.Right) / 2, (rect.Top + rect.Bottom) / 2);
        Point areaMiddle = new(area.Left + (area.Width / 2), area.Top + (area.Height / 2));
        Check(
            found
                && Math.Abs(middle.X - areaMiddle.X) <= area.Width / 20
                && Math.Abs(middle.Y - areaMiddle.Y) <= area.Height / 20
                && area.Contains(Rectangle.FromLTRB(rect.Left, rect.Top, rect.Right, rect.Bottom)),
            $"it shows in the middle of the mouse's monitor's work area, {Where(mouse)}",
            $"the window {rect.Left},{rect.Top} to {rect.Right},{rect.Bottom}; the work area {area}");
    }

    private static void SettingFromTheMenu(TestedApp app)
    {
        ClickSetting(app, TrayMenuItem.ActiveMonitorOnly);
        WaitUntil(
            "the menu's \"The active monitor only\" is saved in the test copy's settings file",
            () => TestedApp.SavedSettings()?.Monitors == MonitorMode.Active,
            () => $"the file holds {TestedApp.SavedSettings()?.ToJson() ?? "no settings"}");
        OpenOnOneMonitor(app, MouseScreen, "and Alt+Tab shows one panel, on the mouse's monitor");
    }

    // The test copy started again reads its settings file: still one panel. "Every monitor"
    // from the menu then saves the defaults, for the next run.
    private static void SettingReadAtStart(TestedApp app)
    {
        WaitUntil("OmniTab's test copy starts again", () => app.CommandWindow() != 0, app.State, 10);
        OpenOnOneMonitor(app, MouseScreen, "it reads the setting from its file: Alt+Tab shows one panel, on the mouse's monitor");
        ClickSetting(app, TrayMenuItem.EveryMonitor);
        WaitUntil(
            "the menu's \"Every monitor\" is saved",
            () => TestedApp.SavedSettings() == new Settings(),
            () => $"the file holds {TestedApp.SavedSettings()?.ToJson() ?? "no settings"}");
    }

    // Start with Windows from the menu, in the test copy's own registry key, never Windows'.
    // Its tick isn't checked (the menu doesn't open), but what it reads: Autostart.IsOn.
    private static void StartWithWindows(TestedApp app)
    {
        Autostart autostart = TestedApp.Autostart;
        string Found() => $"the Run value is {TestedApp.RunValue() ?? "none"}, Startup apps' value {(TestedApp.StartupAppsValue() is byte[] bytes ? Convert.ToHexString(bytes) : "none")}";

        app.Click(TrayMenuItem.StartWithWindows);
        WaitUntil("the menu's Start with Windows writes the test copy's exe, in quotes, in its own Run key", () => autostart.IsOn, Found);

        TestedApp.TurnOffInStartupApps();
        Check(!autostart.IsOn, "Task Manager's \"turned off\" (01 in Startup apps' key) counts as off", Found());
        app.Click(TrayMenuItem.StartWithWindows);
        WaitUntil(
            "a click after Task Manager turned it off turns it on again and deletes Startup apps' value",
            () => autostart.IsOn && TestedApp.StartupAppsValue() == null,
            Found);

        app.Click(TrayMenuItem.StartWithWindows);
        WaitUntil("a click turns it off: the Run value is deleted", () => TestedApp.RunValue() == null, Found);
    }

    // Pause OmniTab: Alt+Tab (in the test copy, the test's command) shows nothing until it's
    // clicked again. That Windows' Alt+Tab works meanwhile is on the user's checklist: the test
    // copy has no hook to remove.
    private static void PauseAndGoOn(TestedApp app)
    {
        app.Click(TrayMenuItem.Pause);
        app.Send(SwitchCommand.OpenForward);
        Thread.Sleep(Settle);
        Check(!app.IsSwitcherShown(), "paused, Alt+Tab shows no switcher", app.State());

        app.Click(TrayMenuItem.Pause);
        app.Send(SwitchCommand.OpenForward);
        WaitUntil("Pause OmniTab clicked again: Alt+Tab shows the switcher", app.IsSwitcherShown, app.State);
        app.Send(SwitchCommand.Cancel);
        WaitUntil("Esc hides it", () => !app.IsSwitcherShown(), app.State);
    }

    // The menu's Exit, as a click on it in the tray: the test copy ends, without an error.
    private static void ExitFromMenu(TestedApp app)
    {
        app.Click(TrayMenuItem.Exit);
        WaitUntil("the menu's Exit ends OmniTab's test copy", () => app.HasEnded, app.State, 5);
        Check(app.ExitCode == 0, "with exit code 0", $"exit code {app.ExitCode}");
    }

    // The test windows' numbers on a shown panel's tiles, in ascending order; window 3's
    // dialog counts as window 3.
    private static List<int> NumbersOn(TestedApp app, nint panel)
    {
        return app.Tiles(panel).Select(tile => NumberOf(tile.Title)).Order().ToList();
    }

    // The number of the test window with this title, window 3's for its dialog; 0 for none.
    private static int NumberOf(string title)
    {
        return title == TestWindows.DialogTitle ? TestWindows.WithDialog
            : Enumerable.Range(1, TestWindows.Count).FirstOrDefault(number => TestWindows.TitleOf(number) == title);
    }

    // Only this panel shows a selection, on this tile; every other shown panel shows none.
    private static void CheckOnlySelected(TestedApp app, nint panel, int expected, string what)
    {
        WaitUntil(
            what,
            () => app.ShownSwitchers().All(shown =>
            {
                List<int> selected = app.Tiles(shown).Where(tile => tile.IsSelected).Select(tile => tile.Index).ToList();
                return shown == panel ? selected.Count == 1 && selected[0] == expected : selected.Count == 0;
            }),
            () => $"expected tile {expected + 1} on {Where(MouseScreen())}; {Panels(app)}");
    }

    // Every shown panel in words, by test window numbers, for a failed check's message.
    private static string Panels(TestedApp app)
    {
        List<nint> shown = app.ShownSwitchers();
        if (shown.Count == 0)
        {
            return "the switcher is hidden";
        }

        return string.Join("; ", shown.Select(panel =>
        {
            string where = TestedApp.ScreenOf(panel) is Screen screen ? Where(screen) : "no monitor";
            List<TileView> tiles = app.Tiles(panel);
            string content = tiles.Count > 0
                ? "test windows " + string.Join(", ", tiles.Select(tile => $"{NumberOf(tile.Title)}{(tile.IsSelected ? " (selected)" : "")}"))
                : TestedApp.LineOf(panel) is string line ? $"\"{line}\"" : "nothing";
            string search = TestedApp.SearchOf(panel) is string text ? $" under the search \"{text}\"" : "";
            return $"on {where}: {content}{search}";
        })) + $"; the mouse on {Where(MouseScreen())}";
    }

    // Alt+Tab shows exactly one panel, on this monitor, with a tile per test window; Esc hides it.
    private static void OpenOnOneMonitor(TestedApp app, Func<Screen> expected, string what)
    {
        app.Send(SwitchCommand.OpenForward);
        WaitUntil(
            what,
            () => app.ShownSwitchers() is [nint panel] && TestedApp.ScreenOf(panel)?.DeviceName == expected().DeviceName,
            () => $"expected one on {Where(expected())}; {app.State()}");
        WaitForTiles(app);

        // Again: the panels of every monitor show one after another.
        Check(app.ShownSwitchers().Count == 1, "and no other panel", app.State());
        app.Send(SwitchCommand.Cancel);
        WaitUntil("Esc hides it", () => !app.IsSwitcherShown(), app.State);
    }

    private static Screen MouseScreen()
    {
        return Screen.FromPoint(Cursor.Position);
    }

    // A monitor in words.
    internal static string Where(Screen screen)
    {
        return screen.Primary ? "the primary monitor" : $"the monitor at {screen.Bounds.X},{screen.Bounds.Y}";
    }

    // The place of test window n's tile.
    internal static int TileOf(TestedApp app, List<TileView> tiles, int number)
    {
        int index = tiles.FindIndex(tile => tile.Title == TestWindows.TitleOf(number));
        Check(index >= 0, $"test window {number} has a tile", app.State());
        return index;
    }

    private static void WaitForFront(TestedApp app, nint window, string what)
    {
        WaitUntil(what, () => GetForegroundWindow() == window, () => $"in front: {DescribeFront(app)}");
    }

    // The test's window is in front, so the test's process may give the front away again.
    private static void GiveFrontBack(TestedApp app, nint front)
    {
        SetForegroundWindow(front);
        WaitForFront(app, front, "the window in front before the switch has the front again");
    }

    // The window in front; another program's only by its process, so the user's titles
    // never land in the test's output.
    private static string DescribeFront(TestedApp app)
    {
        nint front = GetForegroundWindow();
        uint process = ProcessOf(front);
        return front == 0 ? "no window"
            : process == (uint)Environment.ProcessId ? $"\"{TitleOf(front)}\" of the test"
            : process == app.ProcessId ? $"\"{TitleOf(front)}\" of OmniTab's test copy"
            : $"a window of another program (process {process})";
    }

    // One tile per test window; window 3 and its dialog are one group with one tile.
    internal static List<TileView> WaitForTiles(TestedApp app)
    {
        WaitUntil($"it shows {TestWindows.Count} tiles", () => app.Tiles().Count == TestWindows.Count, app.State);
        List<TileView> tiles = app.Tiles();
        List<string> titles = tiles.Select(tile => tile.Title).ToList();
        bool eachOnce = Enumerable.Range(1, TestWindows.Count).All(number =>
            titles.Count(title => title == TestWindows.TitleOf(number)
                || (number == TestWindows.WithDialog && title == TestWindows.DialogTitle)) == 1);
        Check(eachOnce, "one tile per test window, one for the window with a dialog", app.State());
        return tiles;
    }

    // A panel on every monitor, in the middle of its work area, with the same tiles in the same
    // order as the primary monitor's.
    private static void CheckEveryMonitor(TestedApp app, List<TileView> tiles)
    {
        Screen[] screens = Screen.AllScreens;
        WaitUntil($"a panel shows on each of the {screens.Length} monitors", () => app.ShownSwitchers().Count == screens.Length, app.State);
        List<string> titles = tiles.Select(tile => tile.Title).ToList();
        foreach (Screen screen in screens)
        {
            string where = Where(screen);
            nint panel = app.SwitcherOn(screen);
            Check(panel != 0 && IsWindowVisible(panel), $"a panel shows on {where}", app.State());
            List<TileView> own = app.Tiles(panel);
            Check(
                own.Select(tile => tile.Title).SequenceEqual(titles),
                "with the primary monitor's tiles in the same order",
                $"titles: {string.Join(", ", own.Select(tile => tile.Title))}");
            CheckCentred(app, panel, own, screen.WorkingArea);
        }
    }

    // In the middle of its monitor's work area, and the tiles within the panel.
    private static void CheckCentred(TestedApp app, nint switcher, List<TileView> tiles, Rectangle work)
    {
        GetWindowRect(switcher, out RECT panel);
        int left = panel.Left - work.Left;
        int right = work.Right - panel.Right;
        int top = panel.Top - work.Top;
        int bottom = work.Bottom - panel.Bottom;
        Check(
            left >= 0 && right >= 0 && top >= 0 && bottom >= 0 && Math.Abs(left - right) <= 1 && Math.Abs(top - bottom) <= 1,
            "in the middle of that monitor's work area",
            $"panel {panel.Left},{panel.Top} to {panel.Right},{panel.Bottom}; work area {work.Left},{work.Top} to {work.Right},{work.Bottom}");

        bool inside = tiles.All(tile => tile.Bounds.Left >= panel.Left && tile.Bounds.Right <= panel.Right
            && tile.Bounds.Top >= panel.Top && tile.Bounds.Bottom <= panel.Bottom);
        Check(inside, "its tiles' titles are within the panel", app.State());
    }

    // Down to the bottom row and once more there, then Up to the top row and once more, by the
    // rows of the panel on the mouse's monitor, as OmniTab moves. Read again at each step, in
    // case the user moves the mouse to another monitor; one moved between the reading and
    // OmniTab's move can still make a check fail. With one row there (a very wide monitor),
    // only "changes nothing" is checked.
    private static void MoveByRows(TestedApp app)
    {
        int rows = app.Tiles(app.SwitcherUnderCursor()).Select(Top).Distinct().Count();
        Check(rows > 0, "the panel on the mouse's monitor shows tiles, for Up and Down", app.State());
        if (rows == 1)
        {
            Console.WriteLine($"note  the panel on the mouse's monitor has {rows} row: Up and Down are only checked to change nothing");
        }

        int current = SelectedIndex(app);
        Check(current >= 0, "one tile is selected before Up and Down", app.State());
        foreach ((SwitchCommand command, int step) in new[] { (SwitchCommand.Down, 1), (SwitchCommand.Up, -1) })
        {
            while (true)
            {
                List<TileView> tiles = app.Tiles(app.SwitcherUnderCursor());
                int expected = TileInRow(tiles, current, step);
                if (expected == current)
                {
                    app.Send(command);
                    Thread.Sleep(Settle);
                    Check(SelectedIndex(app) == current, $"{command} in the {(step > 0 ? "bottom" : "top")} row changes nothing", app.State());
                    break;
                }

                MoveAndCheck(app, command, expected, $"{command} selects tile {expected + 1}, the nearest in the row {(step > 0 ? "below" : "above")}");
                current = expected;
            }
        }
    }

    // The tile Up (-1) or Down (+1) should select: in the row above or below, the one whose
    // centre is nearest, the left one of two as near; the tile itself in the top or bottom
    // row. Worked out from what UI Automation reads, not with OmniTab's TileLayout, so the
    // test doesn't share a mistake with it. The titles stand for their tiles: each is in its
    // tile at the same offset, a whole number of pixels.
    private static int TileInRow(List<TileView> tiles, int from, int step)
    {
        List<int> tops = tiles.Select(Top).Distinct().Order().ToList();
        int row = tops.IndexOf(Top(tiles[from])) + step;
        if (row < 0 || row >= tops.Count)
        {
            return from;
        }

        int centre = DoubleCentre(tiles[from]);
        TileView? nearest = null;
        foreach (TileView tile in tiles.Where(tile => Top(tile) == tops[row]).OrderBy(tile => tile.Bounds.Left))
        {
            // Strictly nearer, so of two as near the left one stays.
            if (nearest == null || Math.Abs(DoubleCentre(tile) - centre) < Math.Abs(DoubleCentre(nearest) - centre))
            {
                nearest = tile;
            }
        }

        return nearest?.Index ?? from;
    }

    // UI Automation's rectangles are OmniTab's whole pixels turned into WPF's units and back,
    // so they're rounded to whole pixels again before they're compared.
    private static int Top(TileView tile)
    {
        return (int)Math.Round(tile.Bounds.Top);
    }

    // Twice the horizontal centre, so it stays a whole number.
    private static int DoubleCentre(TileView tile)
    {
        return (2 * (int)Math.Round(tile.Bounds.Left)) + (int)Math.Round(tile.Bounds.Width);
    }

    internal static void MoveAndCheck(TestedApp app, SwitchCommand command, int expected, string what)
    {
        app.Send(command);
        CheckSelected(app, expected, what);
    }

    internal static void CheckSelected(TestedApp app, int expected, string what)
    {
        WaitUntil(
            what,
            () => SelectedIndex(app) == expected,
            () => $"expected tile {expected + 1} on every panel; selected: {string.Join(", ", SelectedPerPanel(app).Select(index => index + 1))}; {app.State()}");
    }

    // The selected tile's place, the same on every shown panel; -1 when none shows, or a
    // panel has none or more than one selected, or the panels differ.
    internal static int SelectedIndex(TestedApp app)
    {
        List<int> selected = SelectedPerPanel(app).Distinct().ToList();
        return selected.Count == 1 ? selected[0] : -1;
    }

    // Each shown panel's selected tile; -1 for a panel with none or more than one.
    private static List<int> SelectedPerPanel(TestedApp app)
    {
        return app.ShownSwitchers().Select(panel =>
        {
            List<TileView> selected = app.Tiles(panel).Where(tile => tile.IsSelected).ToList();
            return selected.Count == 1 ? selected[0].Index : -1;
        }).ToList();
    }

    // Neither the test's windows nor OmniTab's test copy are in front.
    internal static void CheckFrontNotTaken(TestedApp app, string what)
    {
        uint process = ProcessOf(GetForegroundWindow());
        Check(process != (uint)Environment.ProcessId && process != app.ProcessId, what, $"in front: {DescribeFront(app)}");
    }
}
