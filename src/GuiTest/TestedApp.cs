using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using OmniTab;
using OmniTab.Core;
using static GuiTest.NativeMethods;

namespace GuiTest;

/// <summary>One tile as UI Automation reads it: its place in the list, its title, where the title is on screen.</summary>
internal sealed record TileView(int Index, string Title, Rect Bounds, bool IsSelected);

/// <summary>
/// OmniTab's test copy: the OmniTab.exe next to this program (GuiTest.csproj puts it
/// there), started with <c>--gui-test</c> and this process's id, so it lists only the test's
/// windows and leaves the keyboard to the user's copy. Hidden; its console lines are kept
/// for the message when a check fails.
/// </summary>
internal sealed class TestedApp : IDisposable
{
    // Overlay.cs's title for the switcher's window.
    private const string SwitcherTitle = "OmniTab switcher";

    private const int KeptLines = 30;

    private readonly Process _process;
    private readonly ConcurrentQueue<string> _output = new();
    private bool _stopped;

    public TestedApp()
    {
        ProcessStartInfo start = new(Path.Combine(AppContext.BaseDirectory, "OmniTab.exe"))
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        start.ArgumentList.Add("--gui-test");
        start.ArgumentList.Add(Environment.ProcessId.ToString(CultureInfo.InvariantCulture));
        _process = Process.Start(start) ?? throw new InvalidOperationException("OmniTab's test copy didn't start.");
        _process.OutputDataReceived += (_, e) => Keep(e.Data);
        _process.ErrorDataReceived += (_, e) => Keep(e.Data);
        _process.BeginOutputReadLine();
        _process.BeginErrorReadLine();
    }

    /// <summary>True while a test copy holds its one-copy lock, e.g. one a stopped test left.</summary>
    public static bool IsRunning()
    {
        if (!Mutex.TryOpenExisting(GuiTestContract.LockName, out Mutex? running))
        {
            return false;
        }

        running.Dispose();
        return true;
    }

    public uint ProcessId => (uint)_process.Id;

    /// <summary>The test copy's last console lines, for a failed check's message.</summary>
    public IEnumerable<string> LastLines => _output;

    /// <summary>
    /// Posts a command to the test copy's command window, as the keyboard hook would send it
    /// in the user's copy. Real keys would reach the user's copy or the window in front.
    /// </summary>
    public void Send(SwitchCommand command)
    {
        Post(GuiTestContract.CommandMessage, (nint)command, command.ToString());
    }

    /// <summary>
    /// Posts a click on the tile at this place in the list to the test copy's command window.
    /// A real click would move the user's mouse, and posted mouse messages reach the switcher
    /// only now and then (docs/research/gui-testing.md).
    /// </summary>
    public void Click(int tile)
    {
        Post(GuiTestContract.ClickMessage, tile, $"a click on tile {tile + 1}");
    }

    /// <summary>
    /// The test copy's command window, or 0 until it's made. The user's copy has none, but a
    /// window of the same title is looked past if it isn't this copy's.
    /// </summary>
    public nint CommandWindow()
    {
        nint window = 0;
        while (true)
        {
            window = FindWindowExW(HWND_MESSAGE, window, null, GuiTestContract.WindowTitle);
            if (window == 0 || ProcessOf(window) == ProcessId)
            {
                return window;
            }
        }
    }

    /// <summary>The switcher's window, shown or not; 0 before it's made.</summary>
    public nint Switcher()
    {
        nint found = 0;
        EnumWindows((hwnd, _) =>
        {
            if (ProcessOf(hwnd) == ProcessId && TitleOf(hwnd) == SwitcherTitle)
            {
                found = hwnd;
                return false;
            }

            return true;
        }, 0);
        return found;
    }

    public bool IsSwitcherShown()
    {
        nint switcher = Switcher();
        return switcher != 0 && IsWindowVisible(switcher);
    }

    /// <summary>
    /// The shown switcher's tiles in the list's order, read through UI Automation from the
    /// titles' automation ids; none while it's hidden.
    /// </summary>
    public List<TileView> Tiles()
    {
        nint switcher = Switcher();
        if (switcher == 0 || !IsWindowVisible(switcher))
        {
            return [];
        }

        Dictionary<string, AutomationElement> byId = [];
        PropertyCondition texts = new(AutomationElement.ControlTypeProperty, ControlType.Text);
        foreach (AutomationElement text in AutomationElement.FromHandle(switcher).FindAll(TreeScope.Descendants, texts))
        {
            byId.TryAdd(text.Current.AutomationId, text);
        }

        List<TileView> tiles = [];
        while (byId.TryGetValue(GuiTestContract.TileId(tiles.Count), out AutomationElement? title))
        {
            AutomationElement.AutomationElementInformation current = title.Current;
            tiles.Add(new TileView(tiles.Count, current.Name, current.BoundingRectangle, current.ItemStatus == GuiTestContract.SelectedStatus));
        }

        return tiles;
    }

    /// <summary>The switcher's state in words, for a failed check's message.</summary>
    public string State()
    {
        if (_process.HasExited)
        {
            return $"OmniTab's test copy ended with exit code {_process.ExitCode}";
        }

        if (!IsSwitcherShown())
        {
            return "the switcher is hidden";
        }

        List<TileView> tiles = Tiles();
        return tiles.Count == 0 ? "the switcher shows no tiles"
            : "tiles: " + string.Join(", ", tiles.Select(tile => $"{tile.Index + 1} \"{tile.Title}\"{(tile.IsSelected ? " (selected)" : "")}"));
    }

    /// <summary>
    /// Ends the test copy, after a failed check or when the test is done with it, and waits
    /// for its last console lines.
    /// </summary>
    public void Stop()
    {
        if (_stopped)
        {
            return;
        }

        _stopped = true;
        try
        {
            _process.Kill();
        }
        catch (InvalidOperationException)
        {
            // It had ended already.
        }

        _process.WaitForExit();
    }

    public void Dispose()
    {
        Stop();
        _process.Dispose();
    }

    private void Post(int message, nint wParam, string what)
    {
        nint window = CommandWindow();
        if (window == 0)
        {
            throw new CheckFailed($"OmniTab's command window isn't there for {what}; {State()}");
        }

        PostMessageW(window, message, wParam, 0);
    }

    private void Keep(string? line)
    {
        if (line == null)
        {
            return;
        }

        _output.Enqueue(line);
        while (_output.Count > KeptLines && _output.TryDequeue(out _))
        {
        }
    }
}
