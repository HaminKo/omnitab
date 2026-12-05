using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using OmniTab.Core;

namespace OmniTab;

public partial class App : Application
{
    // One copy per sign-in: two keyboard hooks would fight over Alt+Tab.
    private const string InstanceLockName = @"Local\OmniTab";

    // The switcher shows this long after Alt+Tab, so a quick Alt+Tab switches without a flash.
    private static readonly TimeSpan RevealDelay = TimeSpan.FromMilliseconds(100);

    // Until To do 6, which removes the console.
    private const string TestCommandsHelp =
        "Commands (type, then Enter): reload = read the settings file again, used from the next Alt+Tab on.\n"
        + "Test commands: unhook = remove the keyboard hook the way Windows would;\n"
        + "stall = make the hook miss Windows' 1-second limit at the next 12 key presses and releases (1.2 s each).";

    private readonly MruOrder _mru = new();
    private Settings _settings = new();
    private Mutex? _instanceLock;
    private ForegroundWatcher? _foregroundWatcher;
    private KeyboardHook? _keyboardHook;
    private GuiTestWindow? _guiTestWindow;
    private Overlays? _overlays;
    private DispatcherTimer? _revealTimer;

    // The GUI test's process in the test copy (--gui-test PID), whose windows are the only
    // ones listed; 0 in the user's copy.
    private uint _testProcess;
    private Process? _testProcessHandle;

    // The open switcher's list and selection; the selection is null while it's closed.
    private IReadOnlyList<WindowInfo> _list = [];
    private Selection? _selection;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        if (TestProcessFrom(e.Args) is not uint testProcess)
        {
            Console.WriteLine("Usage: OmniTab, or OmniTab --gui-test PID for the GUI test's copy (src/GuiTest).");
            Shutdown(1);
            return;
        }

        Mutex instanceLock = new(true, testProcess == 0 ? InstanceLockName : GuiTestContract.LockName, out bool isFirstCopy);
        if (!isFirstCopy)
        {
            instanceLock.Dispose();
            Console.WriteLine(testProcess == 0 ? "OmniTab is already running." : "OmniTab's GUI test copy is already running.");
            Shutdown(1);
            return;
        }

        _instanceLock = instanceLock;
        _testProcess = testProcess;
        _foregroundWatcher = new ForegroundWatcher(_mru.MoveToFront);

        Overlays overlays = new(ignoresMouse: testProcess != 0);
        overlays.TileClicked += OnTileClicked;
        DispatcherTimer revealTimer = new() { Interval = RevealDelay };
        revealTimer.Tick += (_, _) =>
        {
            revealTimer.Stop();
            Stopwatch timer = Stopwatch.StartNew();
            overlays.Reveal();
            Console.WriteLine($"    Switcher shown: icons read and the panels drawn in {timer.ElapsedMilliseconds} ms.");
        };
        _overlays = overlays;
        _revealTimer = revealTimer;

        // The hook's thread only posts; the commands run here, one after another.
        Dispatcher dispatcher = Dispatcher;
        if (testProcess != 0)
        {
            // Ends with its test, also one stopped with Ctrl+C, so none is left running.
            if (!EndWithProcess(testProcess))
            {
                Console.WriteLine($"OmniTab's GUI test copy: there is no process {testProcess}.");
                Shutdown(1);
                return;
            }

            // The test posts the commands and clicks, so the keyboard stays the user's copy's,
            // and the mouse the user's.
            _guiTestWindow = new GuiTestWindow(
                command => dispatcher.InvokeAsync(() => OnCommand(command)),
                tile => dispatcher.InvokeAsync(() => overlays.ClickTile(tile)),
                settings => dispatcher.InvokeAsync(() => UseSettings(settings, "Settings from the test")));
            Console.WriteLine($"OmniTab's GUI test copy: commands and settings from the test, tiles only for process {testProcess}.");
            return;
        }

        UseSettings(SettingsFile.Read(), "Settings");

        _keyboardHook = new KeyboardHook(
            command => dispatcher.InvokeAsync(() => OnCommand(command)),
            installed => dispatcher.InvokeAsync(() => OnReinstalled(installed)));

        // Until To do 6 makes OmniTab a program without a console.
        new Thread(ReadTestCommands) { IsBackground = true, Name = "Console test commands" }.Start();

        Console.WriteLine("OmniTab: Alt+Tab shows the switcher and prints the window list.");
        Console.WriteLine("Tab, Shift+Tab and the arrows move the selection (Up and Down by row), Esc cancels,");
        Console.WriteLine("and releasing Alt or clicking a tile switches to that window. Ctrl+C ends OmniTab.");
        Console.WriteLine(TestCommandsHelp);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _keyboardHook?.Dispose();
        _guiTestWindow?.Dispose();
        _testProcessHandle?.Dispose();
        _foregroundWatcher?.Dispose();
        _instanceLock?.ReleaseMutex();
        _instanceLock?.Dispose();
        base.OnExit(e);
    }

    // No arguments: the user's copy (0). --gui-test PID: the GUI test's copy, for that
    // process. Null for anything else.
    private static uint? TestProcessFrom(string[] args)
    {
        if (args.Length == 0)
        {
            return 0;
        }

        return args.Length == 2 && args[0] == "--gui-test" && uint.TryParse(args[1], out uint process) && process != 0
            ? process
            : null;
    }

    // False when there's no such process, or OmniTab may not watch it. One that ends
    // meanwhile ends OmniTab through its Exited event.
    private bool EndWithProcess(uint processId)
    {
        Process? process = null;
        try
        {
            process = Process.GetProcessById((int)processId);
            Dispatcher dispatcher = Dispatcher;
            process.Exited += (_, _) => dispatcher.InvokeAsync(() => Shutdown());
            process.EnableRaisingEvents = true;
            _testProcessHandle = process;
            return true;
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or Win32Exception)
        {
            process?.Dispose();
            return false;
        }
    }

    private void ReadTestCommands()
    {
        // Null when the console's input is closed.
        while (Console.ReadLine() is string line)
        {
            switch (line.Trim().ToLowerInvariant())
            {
                case "reload":
                    Dispatcher.InvokeAsync(() => UseSettings(SettingsFile.Read(), "Settings from the next Alt+Tab on"));
                    break;
                case "unhook":
                    _keyboardHook?.RemoveForTest();
                    Console.WriteLine("Hook removed. Alt+Tab is Windows' own until OmniTab notices.");
                    break;
                case "stall":
                    _keyboardHook?.StallForTest();
                    Console.WriteLine("The hook stalls at the next 12 key presses and releases, unless Windows removes it first.");
                    break;
                case "":
                    break;
                default:
                    Console.WriteLine(TestCommandsHelp);
                    break;
            }
        }
    }

    // Used from the next Alt+Tab on; an open switcher stays as it is.
    private void UseSettings(Settings settings, string what)
    {
        _settings = settings;
        Console.WriteLine($"{what}: {settings.Describe()}.");
        if (settings.OnlyWindowsOnThisMonitor)
        {
            Console.WriteLine("    The window filter comes in To do 5 step C; until then every panel lists all windows.");
        }
    }

    private static void OnReinstalled(bool installed)
    {
        Console.WriteLine(installed
            ? $"{DateTime.Now:HH:mm:ss} Alt went down without the hook seeing it: hook installed again."
            : $"{DateTime.Now:HH:mm:ss} Alt went down without the hook seeing it, and the hook couldn't be installed again"
                + " (tried again at the next Alt press).");
    }

    private void OnCommand(SwitchCommand command)
    {
        if (command is SwitchCommand.OpenForward or SwitchCommand.OpenBack)
        {
            Open(backward: command == SwitchCommand.OpenBack);
            return;
        }

        if (_selection == null)
        {
            return;
        }

        switch (command)
        {
            case SwitchCommand.Forward:
                _selection.MoveForward();
                ShowSelection(_selection.Index);
                break;
            case SwitchCommand.Back:
                _selection.MoveBack();
                ShowSelection(_selection.Index);
                break;
            case SwitchCommand.Up:
                // By the rows of the panel on the mouse's monitor; without a panel nothing moves.
                _selection.MoveTo(_overlays?.Rows?.TileAbove(_selection.Index) ?? _selection.Index);
                ShowSelection(_selection.Index);
                break;
            case SwitchCommand.Down:
                _selection.MoveTo(_overlays?.Rows?.TileBelow(_selection.Index) ?? _selection.Index);
                ShowSelection(_selection.Index);
                break;
            case SwitchCommand.Switch:
                SwitchAndClose("Alt released");
                break;
            case SwitchCommand.Cancel:
                CloseOverlay();
                Console.WriteLine("Esc: cancelled.");
                _selection = null;
                break;
            case SwitchCommand.CancelAltLost:
                CloseOverlay();
                Console.WriteLine("Alt was released where OmniTab couldn't see it: cancelled.");
                _selection = null;
                break;
        }
    }

    private void OnTileClicked(int index)
    {
        if (_selection == null)
        {
            return;
        }

        // Alt is still held, so the hook still thinks the switcher is open.
        _keyboardHook?.EndSwitch();
        _selection.MoveTo(index);
        SwitchAndClose("Click");
    }

    private void ShowSelection(int index)
    {
        _overlays?.Select(index);
        Console.WriteLine($"> {Describe(index)}");
    }

    private void SwitchAndClose(string cause)
    {
        // Hidden first, so it isn't over the window coming to the front.
        CloseOverlay();
        SwitchToSelected(cause);
        _selection = null;
    }

    private void CloseOverlay()
    {
        _revealTimer?.Stop();
        _overlays?.Dismiss();
    }

    private void SwitchToSelected(string cause)
    {
        if (_selection is not { Index: >= 0 } selection)
        {
            Console.WriteLine($"{cause}: no windows to switch to.");
            return;
        }

        WindowInfo target = _list[selection.Index];
        SwitchResult switched = WindowSwitcher.SwitchTo(target.Handle);
        if (switched.Way is SwitchWay.Direct or SwitchWay.HarmlessKey or SwitchWay.AttachThreadInput)
        {
            // Without waiting for Windows' event, so a fast next Alt+Tab has it first already.
            _mru.MoveToFront(target.Handle);
        }

        string result = switched.Way switch
        {
            SwitchWay.Direct => "SetForegroundWindow worked",
            SwitchWay.HarmlessKey => "worked after a harmless key press",
            SwitchWay.AttachThreadInput => "worked only with AttachThreadInput",
            SwitchWay.Failed => $"FAILED; in front: {DescribeWindow(NativeMethods.GetForegroundWindow())}",
            _ => "the window was closed meanwhile",
        };
        string restored = switched.WasMinimized ? ", restore from minimized started" : "";
        Console.WriteLine(
            $"{cause}: switch to {Describe(selection.Index).TrimStart()}: {result}{restored} ({switched.Milliseconds} ms)");
    }

    private static string DescribeWindow(nint hwnd)
    {
        return hwnd == 0 ? "no window"
            : $"{NativeMethods.ReadText((buffer, size) => NativeMethods.GetWindowTextW(hwnd, buffer, size))}"
                + $"  [{NativeMethods.ReadText((buffer, size) => NativeMethods.GetClassNameW(hwnd, buffer, size))}]";
    }

    private void Open(bool backward)
    {
        Stopwatch timer = Stopwatch.StartNew();

        // An event can come late, so the window in front is asked for.
        nint front = NativeMethods.GetForegroundWindow();
        if (front != 0)
        {
            _mru.MoveToFront(front);
        }

        IReadOnlyList<WindowInfo> windows = WindowReader.ReadAll(_testProcess);
        _list = _mru.Arrange(windows);
        bool frontIsFirst = _list.Count > 0 && new WindowFilter(windows).TileOf(front) == _list[0].Handle;
        _selection = new Selection(_list.Count, frontIsFirst, backward);

        // The window in front itself (a dialog rather than its main window), if it has a tile.
        nint frontMonitor = frontIsFirst ? MonitorReader.OfWindow(front) : 0;
        if (_overlays != null && _overlays.Prepare(_list, _selection.Index, _settings, frontMonitor))
        {
            _revealTimer?.Start();
        }

        timer.Stop();

        Console.WriteLine();
        Console.WriteLine(
            $"--- {DateTime.Now:HH:mm:ss} {(backward ? "Alt+Shift+Tab" : "Alt+Tab")}: {_list.Count} windows, used last first "
            + $"({windows.Count} top-level windows read, thumbnails made and {_overlays?.Count ?? 0} panels laid out in {timer.ElapsedMilliseconds} ms)");
        if (_list.Count > 0 && !frontIsFirst)
        {
            Console.WriteLine("    The window in front has no tile.");
        }

        for (int i = 0; i < _list.Count; i++)
        {
            Console.WriteLine($"{(i == _selection.Index ? ">" : " ")} {Describe(i)}");
        }
    }

    private string Describe(int index)
    {
        return index < 0 ? "nothing (no windows)" : $"{index + 1,3}  {_list[index].Title}  [{_list[index].ClassName}]";
    }
}
