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
        _keyboardHook = new KeyboardHook(command => dispatcher.InvokeAsync(() => OnCommand(command)));

        Console.WriteLine("OmniTab: Alt+Tab prints the window list. Tab, Shift+Tab and the arrows move the selection,");
        Console.WriteLine("Esc cancels, and releasing Alt prints the window it would switch to. Ctrl+C ends OmniTab.");
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _keyboardHook?.Dispose();
        _foregroundWatcher?.Dispose();
        _instanceLock?.ReleaseMutex();
        _instanceLock?.Dispose();
        base.OnExit(e);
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
