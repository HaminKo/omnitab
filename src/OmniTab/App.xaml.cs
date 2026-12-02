using System;
using System.Collections.Generic;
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

    // Until To do 3, which removes the console.
    private const string TestCommandsHelp =
        "Test commands (type, then Enter): unhook = remove the keyboard hook the way Windows would;\n"
        + "stall = make the hook miss Windows' 1-second limit at the next 12 key presses and releases (1.2 s each).";

    private readonly MruOrder _mru = new();
    private Mutex? _instanceLock;
    private ForegroundWatcher? _foregroundWatcher;
    private KeyboardHook? _keyboardHook;

    // The open switcher's list and selection; the selection is null while it's closed.
    private IReadOnlyList<WindowInfo> _list = [];
    private Selection? _selection;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        Mutex instanceLock = new(true, InstanceLockName, out bool isFirstCopy);
        if (!isFirstCopy)
        {
            instanceLock.Dispose();
            Console.WriteLine("OmniTab is already running.");
            Shutdown(1);
            return;
        }

        _instanceLock = instanceLock;
        _foregroundWatcher = new ForegroundWatcher(_mru.MoveToFront);

        // The hook's thread only posts; the commands run here, one after another.
        Dispatcher dispatcher = Dispatcher;
        _keyboardHook = new KeyboardHook(
            command => dispatcher.InvokeAsync(() => OnCommand(command)),
            installed => dispatcher.InvokeAsync(() => OnReinstalled(installed)));

        // Until To do 3 makes OmniTab a program without a console.
        new Thread(ReadTestCommands) { IsBackground = true, Name = "Console test commands" }.Start();

        Console.WriteLine("OmniTab: Alt+Tab prints the window list. Tab, Shift+Tab and the arrows move the selection,");
        Console.WriteLine("Esc cancels, and releasing Alt prints the window it would switch to. Ctrl+C ends OmniTab.");
        Console.WriteLine(TestCommandsHelp);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _keyboardHook?.Dispose();
        _foregroundWatcher?.Dispose();
        _instanceLock?.ReleaseMutex();
        _instanceLock?.Dispose();
        base.OnExit(e);
    }

    private void ReadTestCommands()
    {
        // Null when the console's input is closed.
        while (Console.ReadLine() is string line)
        {
            switch (line.Trim().ToLowerInvariant())
            {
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
                Console.WriteLine($"> {Describe(_selection.Index)}");
                break;
            case SwitchCommand.Back:
                _selection.MoveBack();
                Console.WriteLine($"> {Describe(_selection.Index)}");
                break;
            case SwitchCommand.Switch:
                Console.WriteLine($"Alt released: would switch to {Describe(_selection.Index).TrimStart()}");
                _selection = null;
                break;
            case SwitchCommand.Cancel:
                Console.WriteLine("Esc: cancelled.");
                _selection = null;
                break;
            case SwitchCommand.CancelAltLost:
                Console.WriteLine("Alt was released where OmniTab couldn't see it: cancelled.");
                _selection = null;
                break;
        }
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

        IReadOnlyList<WindowInfo> windows = WindowReader.ReadAll();
        _list = _mru.Arrange(windows);
        bool frontIsFirst = _list.Count > 0 && new WindowFilter(windows).TileOf(front) == _list[0].Handle;
        _selection = new Selection(_list.Count, frontIsFirst, backward);
        timer.Stop();

        Console.WriteLine();
        Console.WriteLine(
            $"--- {DateTime.Now:HH:mm:ss} {(backward ? "Alt+Shift+Tab" : "Alt+Tab")}: {_list.Count} windows, used last first "
            + $"({windows.Count} top-level windows read in {timer.ElapsedMilliseconds} ms)");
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
