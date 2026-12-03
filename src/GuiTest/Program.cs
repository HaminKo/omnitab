using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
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
    // A command that changes nothing can't be waited for; this long is plenty for OmniTab
    // to have handled it (it takes a few milliseconds).
    private static readonly TimeSpan Settle = TimeSpan.FromMilliseconds(300);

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

        Stopwatch watch = Stopwatch.StartNew();
        using TestWindows windows = new(behindBackdrop: screenshots);
        using TestedApp app = new();
        try
        {
            WaitUntil("OmniTab's test copy starts and takes commands", () => app.CommandWindow() != 0, app.State, 10);
            if (screenshots)
            {
                Screenshots.Take(app, windows, names);
                Console.WriteLine($"Saved {names.Count} screenshot{(names.Count == 1 ? "" : "s")} in {watch.Elapsed.TotalSeconds:0.0} s, in {Screenshots.Folder}.");
                return 0;
            }

            OpenMoveAndCancel(app);
            OpenBackward(app);
            SwitchWithAlt(app, windows);
            ClickMinimized(app, windows);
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
    }

    private static void OpenMoveAndCancel(TestedApp app)
    {
        app.Send(SwitchCommand.OpenForward);
        WaitUntil("Alt+Tab shows the switcher", app.IsSwitcherShown, app.State);
        List<TileView> tiles = WaitForTiles(app);
        CheckCentred(app, tiles);
        CheckSelected(app, 0, "the first tile is selected, as the window in front (the user's) has no tile");

        int last = tiles.Count - 1;
        MoveAndCheck(app, SwitchCommand.Forward, 1, "Tab selects the next tile");
        MoveAndCheck(app, SwitchCommand.Back, 0, "Shift+Tab selects the one before");
        MoveAndCheck(app, SwitchCommand.Back, last, "Shift+Tab on the first tile selects the last");
        MoveAndCheck(app, SwitchCommand.Forward, 0, "Tab on the last tile selects the first");
        MoveByRows(app, tiles);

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

    // Releasing Alt switches to the selected tile's window; the next Alt+Tab has that window
    // first, as the window in front, and starts on the second tile.
    private static void SwitchWithAlt(TestedApp app, TestWindows windows)
    {
        const int number = 2;
        nint front = GetForegroundWindow();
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
        app.Send(SwitchCommand.Switch);
        WaitUntil("releasing Alt hides the switcher", () => !app.IsSwitcherShown(), app.State);
        WaitForFront(app, windows.Handles[number - 1], $"and brings test window {number} to the front");

        app.Send(SwitchCommand.OpenForward);
        WaitUntil("the next Alt+Tab shows the switcher", app.IsSwitcherShown, app.State);
        tiles = WaitForTiles(app);
        Check(tiles[0].Title == TestWindows.TitleOf(number), $"its first tile is test window {number}, the window in front", app.State());
        CheckSelected(app, 1, "it starts on the second tile");
        app.Send(SwitchCommand.Cancel);
        WaitUntil("Esc hides it", () => !app.IsSwitcherShown(), app.State);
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
        GiveFrontBack(app, front);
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

    // In the middle of the primary monitor's work area, and the tiles within the panel.
    private static void CheckCentred(TestedApp app, List<TileView> tiles)
    {
        GetWindowRect(app.Switcher(), out RECT panel);
        Rectangle work = Screen.PrimaryScreen?.WorkingArea ?? Rectangle.Empty;
        int left = panel.Left - work.Left;
        int right = work.Right - panel.Right;
        int top = panel.Top - work.Top;
        int bottom = work.Bottom - panel.Bottom;
        Check(
            left >= 0 && right >= 0 && top >= 0 && bottom >= 0 && Math.Abs(left - right) <= 1 && Math.Abs(top - bottom) <= 1,
            "the panel is in the middle of the primary monitor's work area",
            $"panel {panel.Left},{panel.Top} to {panel.Right},{panel.Bottom}; work area {work.Left},{work.Top} to {work.Right},{work.Bottom}");

        bool inside = tiles.All(tile => tile.Bounds.Left >= panel.Left && tile.Bounds.Right <= panel.Right
            && tile.Bounds.Top >= panel.Top && tile.Bounds.Bottom <= panel.Bottom);
        Check(inside, "the tiles' titles are within the panel", app.State());
    }

    // Down to the bottom row and once more there, then Up to the top row and once more.
    private static void MoveByRows(TestedApp app, List<TileView> tiles)
    {
        int rows = tiles.Select(Top).Distinct().Count();
        Check(rows > 1, "the tiles fill more than one row, so Up and Down can be checked", $"{rows} row on this monitor");

        int current = SelectedIndex(app);
        Check(current >= 0, "one tile is selected before Up and Down", app.State());
        foreach ((SwitchCommand command, int step) in new[] { (SwitchCommand.Down, 1), (SwitchCommand.Up, -1) })
        {
            while (true)
            {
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
        WaitUntil(what, () => SelectedIndex(app) == expected, () => $"expected tile {expected + 1}; {app.State()}");
    }

    // The selected tile's place; -1 when none or more than one is selected.
    internal static int SelectedIndex(TestedApp app)
    {
        List<TileView> selected = app.Tiles().Where(tile => tile.IsSelected).ToList();
        return selected.Count == 1 ? selected[0].Index : -1;
    }

    // Neither the test's windows nor OmniTab's test copy are in front.
    internal static void CheckFrontNotTaken(TestedApp app, string what)
    {
        uint process = ProcessOf(GetForegroundWindow());
        Check(process != (uint)Environment.ProcessId && process != app.ProcessId, what, $"in front: {DescribeFront(app)}");
    }
}
