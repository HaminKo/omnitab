using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Windows;
using OmniTab.Core;

namespace OmniTab;

public partial class App : Application
{
    // One copy per sign-in: two keyboard hooks would fight over Alt+Tab.
    private const string InstanceLockName = @"Local\OmniTab";

    private readonly MruOrder _mru = new();
    private Mutex? _instanceLock;
    private ForegroundWatcher? _foregroundWatcher;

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
        _foregroundWatcher = new ForegroundWatcher(OnForeground);
        Console.WriteLine("OmniTab prints the Alt+Tab list whenever the window in front changes. Ctrl+C ends it.");
        PrintList();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _foregroundWatcher?.Dispose();
        _instanceLock?.ReleaseMutex();
        _instanceLock?.Dispose();
        base.OnExit(e);
    }

    private void OnForeground(nint hwnd)
    {
        _mru.MoveToFront(hwnd);
        PrintList();
    }

    private void PrintList()
    {
        Stopwatch timer = Stopwatch.StartNew();

        // At start no event has come yet, and an event can come late.
        nint front = NativeMethods.GetForegroundWindow();
        if (front != 0)
        {
            _mru.MoveToFront(front);
        }

        IReadOnlyList<WindowInfo> windows = WindowReader.ReadAll();
        IReadOnlyList<WindowInfo> list = _mru.Arrange(windows);
        timer.Stop();

        Console.WriteLine();
        Console.WriteLine(
            $"--- {DateTime.Now:HH:mm:ss}: {list.Count} windows, used last first "
            + $"({windows.Count} top-level windows read in {timer.ElapsedMilliseconds} ms)");
        for (int i = 0; i < list.Count; i++)
        {
            Console.WriteLine($"{i + 1,3}  {list[i].Title}  [{list[i].ClassName}]");
        }
    }
}
