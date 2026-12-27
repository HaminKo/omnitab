using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Security;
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

    // With the window filter, how often the mouse's monitor is read while the switcher is open.
    private static readonly TimeSpan FollowInterval = TimeSpan.FromMilliseconds(50);

    // After a display change the switcher shows again this much later, so Windows can finish
    // changing the monitors, which it can do in several steps (a guess; not measured). Not
    // made longer by more changes meanwhile, so the switcher never stays hidden for long.
    private static readonly TimeSpan ReopenDelay = TimeSpan.FromMilliseconds(300);

    // With the switcher closed, the monitors are read again this long after the last display
    // or work-area change, and the panels brought up to date if they differ, so the next
    // Alt+Tab doesn't (making all four took 0.15 to 1.3 s; To do 11). Not always long enough
    // for the taskbar on a monitor just connected to change its work area (measured
    // 2026-12-08: it came later), but that change only re-centres the kept panels.
    private static readonly TimeSpan RereadDelay = TimeSpan.FromSeconds(1);

    // A monitor plugged in takes the spare panel; a new one is made this long after the last
    // display or work-area change, when making a window should be quick again: 1 s after a
    // plug-in it still took about 1 s (To do 13). Shorter in the GUI test's copy, so the test
    // sees it.
    private static readonly TimeSpan SpareDelay = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan TestSpareDelay = TimeSpan.FromSeconds(2);

    // While a window asked to close is still listed, how often it's checked: its tile goes at
    // the first check after it closed.
    private static readonly TimeSpan CloseCheckInterval = TimeSpan.FromMilliseconds(50);

    // The hook's harmless key press at an Alt+Tab is logged from this long on (and when Alt was
    // up by its end), counted from the Tab: usually about
    // 2 to 82 ms (measured from the switch's press); 799 and 861 ms right after a monitor was
    // plugged in (To do 13), when it may come after Alt's release.
    private const long SlowOpenKeyMilliseconds = 200;

    private readonly MruOrder _mru = new();

    // The windows asked to close in this switch whose tiles are still listed.
    private readonly Dictionary<nint, WindowInfo> _closing = [];
    private Settings _settings = new();
    private Mutex? _instanceLock;
    private ForegroundWatcher? _foregroundWatcher;
    private KeyboardHook? _keyboardHook;
    private GuiTestWindow? _guiTestWindow;
    private TrayIcon? _trayIcon;

    // The settings window while it's open: one at a time.
    private SettingsWindow? _settingsWindow;
    private TextWriter? _log;
    private DisplayWatcher? _displayWatcher;
    private Overlays? _overlays;
    private DispatcherTimer? _revealTimer;
    private DispatcherTimer? _followTimer;
    private DispatcherTimer? _reopenTimer;
    private DispatcherTimer? _rereadTimer;
    private DispatcherTimer? _spareTimer;
    private DispatcherTimer? _closeTimer;

    // The GUI test's process in the test copy (--gui-test PID), whose windows are the only
    // ones listed; 0 in the user's copy.
    private uint _testProcess;
    private Process? _testProcessHandle;

    // The open switcher's panels, lists and selections; null while it's closed.
    private SwitcherLists? _switcher;

    // Pause OmniTab in the menu: no keyboard hook, so Alt+Tab is Windows'. Until it's clicked
    // again or OmniTab exits; not saved.
    private bool _paused;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // An error in the menu's code ends OmniTab, as anywhere else, instead of WinForms'
        // dialog that offers to go on.
        System.Windows.Forms.Application.SetUnhandledExceptionMode(System.Windows.Forms.UnhandledExceptionMode.ThrowException);

        // The tray menu is WinForms in WPF's message loop: this passes it the messages WinForms'
        // own loop would (its keys, such as Esc and the arrows).
        System.Windows.Forms.Integration.WindowsFormsHost.EnableWindowsFormsInterop();
        AppDomain.CurrentDomain.UnhandledException += (_, crash) => Console.WriteLine($"{DateTime.Now:yyyy-MM-dd HH:mm:ss} OmniTab crashed: {crash.ExceptionObject}");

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
            if (testProcess == 0)
            {
                MessageBox.Show("OmniTab is already running. Its icon is in the tray, by the clock, or under the ^ arrow there.", "OmniTab", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            else
            {
                Console.WriteLine("OmniTab's GUI test copy is already running.");
            }

            Shutdown(1);
            return;
        }

        // The user's copy has no console; the test copy's output goes to the test.
        if (testProcess == 0)
        {
            _log = LogFile.Open();
            Console.SetOut(_log);
            Console.WriteLine($"=== {DateTime.Now:yyyy-MM-dd HH:mm:ss} OmniTab started: {Environment.ProcessPath}, based on commit {BuiltFrom()}");
        }

        _instanceLock = instanceLock;
        _testProcess = testProcess;
        // Not while switching: a window that comes to the front then (the one Windows activates
        // when the window in front closes) would move the tiles of the switcher laid out again.
        // Open asks for the window in front anyway, and a switch moves its window first.
        _foregroundWatcher = new ForegroundWatcher(hwnd =>
        {
            if (_switcher == null)
            {
                _mru.MoveToFront(hwnd);
            }
        });

        Overlays overlays = new(ignoresMouse: testProcess != 0);
        overlays.TileClicked += OnTileClicked;
        overlays.CloseClicked += OnCloseClicked;

        // Also when no display or work-area change comes (say, only a scale changed), so a used
        // spare is always made again; a running timer keeps its time.
        overlays.SpareTaken += () =>
        {
            if (_spareTimer?.IsEnabled == false)
            {
                _spareTimer.Start();
            }
        };
        DispatcherTimer revealTimer = new() { Interval = RevealDelay };
        revealTimer.Tick += (_, _) =>
        {
            revealTimer.Stop();
            Stopwatch timer = Stopwatch.StartNew();
            (TimeSpan icons, string eachPanel) = overlays.Reveal();
            Console.WriteLine(
                $"    Switcher shown: icons read in {icons.TotalMilliseconds:0} ms, the panels drawn in {(timer.Elapsed - icons).TotalMilliseconds:0} ms"
                + (eachPanel.Length > 0 ? $" (each by its monitor's top-left corner: {eachPanel})." : "."));
        };
        _overlays = overlays;
        _revealTimer = revealTimer;
        _followTimer = new DispatcherTimer { Interval = FollowInterval };
        _followTimer.Tick += (_, _) => FollowMouse();
        _reopenTimer = new DispatcherTimer { Interval = ReopenDelay };
        _reopenTimer.Tick += (_, _) => Reopen();
        _rereadTimer = new DispatcherTimer { Interval = RereadDelay };
        _rereadTimer.Tick += (_, _) => ReadMonitorsAgain();
        _spareTimer = new DispatcherTimer { Interval = testProcess != 0 ? TestSpareDelay : SpareDelay };
        _spareTimer.Tick += (_, _) => MakeSpare();
        _closeTimer = new DispatcherTimer { Interval = CloseCheckInterval };
        _closeTimer.Tick += (_, _) => CheckClosing();

        // Each copy its own file: the test copy never reads or writes the user's.
        SettingsFile settingsFile = new(testProcess == 0 ? SettingsFile.UserPath : GuiTestContract.SettingsPath);
        UseSettings(settingsFile.Read(out string report), report);

        // Windows' Run key in the user's copy; the test copy's key of its own, which Windows never reads.
        Autostart autostart = new(
            testProcess == 0 ? Autostart.WindowsKey : GuiTestContract.RegistryKey,
            Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "OmniTab.exe"));

        // The menu and the settings window change the same settings, each shown in the other.
        void ChangeStartWithWindows(bool on)
        {
            SetStartWithWindows(autostart, on);
            _settingsWindow?.ShowSettings();
        }

        SettingsWindow NewSettingsWindow() => new(
            () => _settings,
            settings => ChangeSettings(settingsFile, settings, "From the settings window."),
            () => StartsWithWindows(autostart),
            ChangeStartWithWindows);

        // Exit after the click is done, so the menu has finished with it before shutting down.
        TrayMenu menu = new(
            () => OpenSettings(NewSettingsWindow),
            () => _settings,
            settings => ChangeSettings(settingsFile, settings, "From the menu."),
            () => StartsWithWindows(autostart),
            ChangeStartWithWindows,
            () => _paused,
            SetPaused,
            exit: () => Dispatcher.InvokeAsync(() => Shutdown()));

        // The hook's thread only posts; the commands run here, one after another.
        Dispatcher dispatcher = Dispatcher;

        // Through the dispatcher too, so a display change comes after the commands posted before it.
        _displayWatcher = new DisplayWatcher(
            () => dispatcher.InvokeAsync(() => OnDisplayChanged()),
            () => dispatcher.InvokeAsync(OnWorkAreaChanged));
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
                (command, typed) => Post(dispatcher, command, typed),
                (tile, onClose) => dispatcher.InvokeAsync(() => overlays.ClickTile(tile, onClose)),
                (tile, onClose) => dispatcher.InvokeAsync(() => overlays.HoverTile(tile, onClose)),
                settings => dispatcher.InvokeAsync(() => UseSettings(settings, "From the test, not saved.")),
                item => dispatcher.InvokeAsync(() => menu.Click(item)),
                (show, x, y) => dispatcher.InvokeAsync(() =>
                {
                    if (show == MenuShow.Close)
                    {
                        menu.Close();
                    }
                    else
                    {
                        menu.OpenAt(x, y, show == MenuShow.OpenWithLook);
                    }
                }),
                () => dispatcher.InvokeAsync(() => OnDisplayChanged(everyMonitorNew: true)));
            Console.WriteLine($"OmniTab's GUI test copy: commands from the test, tiles only for process {testProcess}.");
            return;
        }

        _keyboardHook = NewKeyboardHook();
        _trayIcon = new TrayIcon(menu.OpenAtMouse);
        Console.WriteLine(
            $"The switcher opens with {_settings.DescribeHotkeys()}; each one is logged here with its window list. Exit is in the tray icon's menu.");
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _keyboardHook?.Dispose();
        _guiTestWindow?.Dispose();
        _displayWatcher?.Dispose();
        _testProcessHandle?.Dispose();
        _foregroundWatcher?.Dispose();
        _trayIcon?.Dispose();
        _instanceLock?.ReleaseMutex();
        _instanceLock?.Dispose();
        if (_log != null)
        {
            Console.WriteLine($"=== {DateTime.Now:yyyy-MM-dd HH:mm:ss} OmniTab exited.");
            Console.SetOut(TextWriter.Null);
            _log.Dispose();
        }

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

    // The git commit this copy was built from, which the .NET SDK adds after a + to the
    // version ("0.1.0+8e8d98e..."); changes not yet committed then don't show.
    private static string BuiltFrom()
    {
        string version = typeof(App).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "";
        int plus = version.IndexOf('+', StringComparison.Ordinal);
        return plus < 0 ? "unknown" : version[(plus + 1)..Math.Min(version.Length, plus + 8)];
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

    // Used from the next Alt+Tab on, the hotkeys from the hook's next key; an open switcher
    // stays as it is, an open settings window shows them. Where they come from goes in the log with them.
    private void UseSettings(Settings settings, string from)
    {
        _settings = settings;
        _keyboardHook?.SetHotkeys(settings);
        Console.WriteLine($"Settings: {settings.Describe()}. {from}");
        _settingsWindow?.ShowSettings();
    }

    // A click in the menu or the settings window: used, and saved for the next start.
    private void ChangeSettings(SettingsFile file, Settings settings, string from)
    {
        file.Save(settings, out string report);
        UseSettings(settings, $"{from} {report}");
    }

    // The menu's "Settings...": the window, centred on the mouse's monitor, or the open one
    // brought to the front. The user's copy has the front from the menu, so the window takes
    // it; the test copy's shows without taking the front, as its menu does.
    private void OpenSettings(Func<SettingsWindow> newWindow)
    {
        bool takeFront = _testProcess == 0;
        if (_settingsWindow is SettingsWindow open)
        {
            if (open.WindowState == WindowState.Minimized)
            {
                open.WindowState = WindowState.Normal;
            }

            if (takeFront)
            {
                open.Activate();
            }

            return;
        }

        SettingsWindow window = newWindow();
        window.Closed += (_, _) => _settingsWindow = null;
        window.ShowActivated = takeFront;
        window.Show();
        _settingsWindow = window;
    }

    // The tick, as the registry has it. One that can't be read counts as off, and is logged
    // rather than ending OmniTab.
    private static bool StartsWithWindows(Autostart autostart)
    {
        try
        {
            return autostart.IsOn;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or SecurityException)
        {
            Console.WriteLine($"Start with Windows couldn't be read: {e.Message}");
            return false;
        }
    }

    // A click in the menu. The tick shows what the registry has, also after a failed change.
    private static void SetStartWithWindows(Autostart autostart, bool on)
    {
        try
        {
            autostart.Set(on);
            Console.WriteLine(on
                ? $"Start with Windows: on. HKCU\\{autostart.RunKey} {Autostart.ValueName} = {autostart.Command}"
                : $"Start with Windows: off. HKCU\\{autostart.RunKey} {Autostart.ValueName} deleted.");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or SecurityException)
        {
            Console.WriteLine($"Start with Windows couldn't be turned {(on ? "on" : "off")}: {e.Message}");
        }
    }

    // The hook's thread only posts; the commands run on the app's thread, one after another.
    private KeyboardHook NewKeyboardHook()
    {
        Dispatcher dispatcher = Dispatcher;
        return new KeyboardHook(
            (command, typed) => Post(dispatcher, command, typed),
            installed => dispatcher.InvokeAsync(() => OnReinstalled(installed)),
            (tab, milliseconds, altDown) =>
            {
                if (milliseconds >= SlowOpenKeyMilliseconds || !altDown)
                {
                    dispatcher.InvokeAsync(() => OnLateOpenKey(tab, milliseconds, altDown));
                }
            },
            () => dispatcher.InvokeAsync(OnStuckKeyFreed),
            _settings);
    }

    // Logged when slow, or when it may have come too late to keep the program in front from
    // seeing a lone Alt press.
    private static void OnLateOpenKey(DateTime tab, long milliseconds, bool altDown)
    {
        string alt = altDown ? "" : "; Alt was up when it returned, so it may have come after Alt's release";
        Console.WriteLine($"{tab:HH:mm:ss.fff} The hook's harmless key press at this open took {milliseconds} ms from the hotkey{alt}.");
    }

    // Pause OmniTab in the menu. Paused, the hook is removed, so Windows' Alt+Tab works at once,
    // and commands the hook posted before it went are ignored (OnCommand); an open switcher
    // closes without a switch; a key it swallowed and still held then has its release reach
    // the window in front. Going on installs a new hook, which starts with no keys held: an Alt
    // already held stays Windows' (and the Alt check reinstalls the hook once, logged). In the
    // test copy, which has no hook, only the test's commands are ignored. The window order is
    // still kept meanwhile.
    private void SetPaused(bool paused)
    {
        if (paused == _paused)
        {
            return;
        }

        if (paused)
        {
            _paused = true;
            if (_switcher != null)
            {
                CloseSwitcher();
                Console.WriteLine("The switcher was open: closed.");
            }

            _keyboardHook?.Dispose();
            _keyboardHook = null;
            _trayIcon?.ShowPaused(true);
            Console.WriteLine($"{DateTime.Now:HH:mm:ss} Paused: the keyboard hook is removed, so Alt+Tab is Windows' until Pause OmniTab is clicked again.");
            return;
        }

        if (_testProcess == 0)
        {
            try
            {
                _keyboardHook = NewKeyboardHook();
            }
            catch (Win32Exception e)
            {
                Console.WriteLine($"{DateTime.Now:HH:mm:ss} The keyboard hook couldn't be installed, so OmniTab stays paused: {e.Message}");
                return;
            }
        }

        _paused = false;
        _trayIcon?.ShowPaused(false);
        Console.WriteLine($"{DateTime.Now:HH:mm:ss} Going on: the keyboard hook is installed, Alt+Tab shows OmniTab's switcher.");
    }

    private static void OnReinstalled(bool installed)
    {
        Console.WriteLine(installed
            ? $"{DateTime.Now:HH:mm:ss} Alt went down without the hook seeing it: hook installed again."
            : $"{DateTime.Now:HH:mm:ss} Alt went down without the hook seeing it, and the hook couldn't be installed again"
                + " (tried again at the next Alt press).");
    }

    // Without the key's name: the log doesn't record what is typed outside the switcher.
    private static void OnStuckKeyFreed()
    {
        Console.WriteLine($"{DateTime.Now:HH:mm:ss} A key's release was passed on: Windows still had the key down.");
    }

    // Stamped where it's posted (also on the hook's thread), so Open can log how long the
    // command waited for the app's thread.
    private void Post(Dispatcher dispatcher, SwitchCommand command, char typed)
    {
        long posted = Stopwatch.GetTimestamp();
        dispatcher.InvokeAsync(() => OnCommand(command, typed, posted));
    }

    // typed: the character of a Type command; '\0' for the others.
    private void OnCommand(SwitchCommand command, char typed, long posted)
    {
        // Posted by the hook before Pause removed it, or by the test while its copy is paused.
        if (_paused)
        {
            return;
        }

        if (SwitchCommands.Opens(command))
        {
            Open(
                filtered: command is SwitchCommand.OpenFilteredForward or SwitchCommand.OpenFilteredBack,
                backward: command is SwitchCommand.OpenBack or SwitchCommand.OpenFilteredBack,
                posted);
            return;
        }

        if (_switcher is not SwitcherLists switcher)
        {
            return;
        }

        // The keys act on the panel on the mouse's monitor, also before the timer saw it move there.
        FollowMouse();
        switch (command)
        {
            case SwitchCommand.Forward:
                switcher.MoveForward();
                ShowSelection(switcher);
                break;
            case SwitchCommand.Back:
                switcher.MoveBack();
                ShowSelection(switcher);
                break;
            case SwitchCommand.Up:
            case SwitchCommand.Down:
                MoveByRow(switcher, up: command == SwitchCommand.Up);
                ShowSelection(switcher);
                break;
            case SwitchCommand.CloseWindow:
                // Only a window whose tile was seen selected: not before the panels show.
                if (_overlays?.IsShown == true)
                {
                    CloseWindow(switcher.Selected, "Delete");
                }
                else
                {
                    Console.WriteLine("Delete before the switcher showed: nothing closed.");
                }

                break;
            case SwitchCommand.Switch:
            case SwitchCommand.Enter:
                // Hidden first, so it isn't over the window coming to the front.
                CloseSwitcher();
                SwitchTo(switcher.Selected, command == SwitchCommand.Enter ? "Enter" : "Alt released");
                break;
            case SwitchCommand.Cancel:
                CloseSwitcher();
                Console.WriteLine("Esc: cancelled.");
                break;
            case SwitchCommand.CancelAltLost:
                CloseSwitcher();
                Console.WriteLine("Alt was released where OmniTab couldn't see it: cancelled.");
                break;
            case SwitchCommand.CancelFrontChanged:
                CloseSwitcher();
                Console.WriteLine($"{DateTime.Now:HH:mm:ss.fff} Another window came to the front: cancelled.");
                break;
            case SwitchCommand.Type:
                Search(switcher, switcher.Search + typed);
                break;
            case SwitchCommand.Erase:
                if (switcher.IsSearching)
                {
                    Search(switcher, switcher.Search[..^1]);
                }

                break;
        }
    }

    // A key typed or Backspace while switching: the panels list only the windows whose title
    // or program's name holds the text, each selection starting anew (SwitcherLists.WithSearch), laid out again
    // in place as after a closed window. While the switcher waits to show again after a display
    // change, only the lists change, and Reopen keeps the search.
    private void Search(SwitcherLists before, string text)
    {
        Stopwatch timer = Stopwatch.StartNew();
        SwitcherLists switcher = before.WithSearch(text);
        if (_reopenTimer?.IsEnabled == true)
        {
            _switcher = switcher;
        }
        else
        {
            LayOut(switcher);
        }

        timer.Stop();
        Console.WriteLine(
            $"Search \"{switcher.Search}\": {switcher.Matches.Count} of {switcher.WindowCount} windows match ({timer.ElapsedMilliseconds} ms);"
            + $" selected: {DescribeSelected(switcher.Active)}");
    }

    // The active panel becomes the one on the mouse's monitor. With the window filter its
    // selection shows there at once, and the other panels show none.
    private void FollowMouse()
    {
        if (_switcher is SwitcherLists switcher && switcher.Follow(MonitorReader.UnderCursor()) && switcher.IsFiltered)
        {
            _overlays?.ShowSelection();
            Console.WriteLine($"The mouse is on {Where(switcher.Active?.Monitor)}: > {DescribeSelected(switcher.Active)}");
        }
    }

    // By the rows of the active panel's tiles; without tiles nothing moves.
    private void MoveByRow(SwitcherLists switcher, bool up)
    {
        if (switcher.Active is PanelList panel && _overlays?.RowsOf(panel) is TileLayout rows)
        {
            int from = panel.Selection.Index;
            switcher.MoveTo(up ? rows.TileAbove(from) : rows.TileBelow(from));
        }
    }

    private void OnTileClicked(WindowInfo window)
    {
        if (_switcher == null)
        {
            return;
        }

        // Alt is still held, or a key was typed, so the hook still thinks the switcher is open.
        _keyboardHook?.EndSwitch();
        CloseSwitcher();
        SwitchTo(window, "Click");
    }

    // The same as Delete on the tile, which needn't be selected: the switcher stays open, and
    // the selection keeps its window.
    private void OnCloseClicked(WindowInfo window)
    {
        if (_switcher != null)
        {
            CloseWindow(window, "Click on X");
        }
    }

    // A monitor plugged in or out, another resolution or another primary, while the switcher
    // is open (also before it showed): its panels may be on a monitor that's gone, so they hide
    // at once. The switch goes on, as Alt is still held or a key was typed: the keys still move
    // the selection, and Alt's release (before typing), Enter or Esc ends it as usual. ReopenDelay after the first change, Reopen shows
    // it again on the monitors as they are then; a change after that hides it again.
    // But with the monitors exactly as the open switcher has them, it stays open: an Alt+Tab
    // right after a plug-in can find the new monitor before this change comes (To do 13).
    // Each change is logged, also with the switcher closed: after plugging in a monitor, the
    // log shows how long Windows kept changing the monitors (To do 11). With the switcher
    // closed, the panels are brought up to date RereadDelay later (ReadMonitorsAgain).
    // everyMonitorNew: from the GUI test, whose fake changes leave the monitors as they are
    // (Overlays.CountEveryMonitorAsNew).
    private void OnDisplayChanged(bool everyMonitorNew = false)
    {
        Console.WriteLine(
            $"{DateTime.Now:HH:mm:ss.fff} The display changed (WM_DISPLAYCHANGE)"
            + (everyMonitorNew ? ", every monitor counting as new (from the test)." : "."));
        if (everyMonitorNew)
        {
            _overlays?.CountEveryMonitorAsNew();
        }

        RestartChangeTimers();
        if (_switcher == null)
        {
            return;
        }

        if (_reopenTimer?.IsEnabled != true && _overlays?.MonitorsDiffer() == false)
        {
            Console.WriteLine("    The monitors are the ones the switcher has: it stays open.");
            return;
        }

        _revealTimer?.Stop();
        _followTimer?.Stop();
        _overlays?.Dismiss();
        if (_reopenTimer?.IsEnabled != true)
        {
            Console.WriteLine($"The monitors changed: the switcher hides and shows again in {ReopenDelay.TotalMilliseconds} ms.");
            _reopenTimer?.Start();
        }
    }

    // A monitor's work area changed, as when the taskbar appears on a monitor just connected,
    // after its display change. An open switcher is left as it is.
    private void OnWorkAreaChanged()
    {
        Console.WriteLine($"{DateTime.Now:HH:mm:ss.fff} The work area changed (WM_SETTINGCHANGE, SPI_SETWORKAREA).");
        RestartChangeTimers();
    }

    // Started again at every change, so the monitors are read once, after the last one, and a
    // spare panel is made only once the changes have stopped for a while.
    private void RestartChangeTimers()
    {
        _rereadTimer?.Stop();
        _rereadTimer?.Start();
        _spareTimer?.Stop();
        _spareTimer?.Start();
    }

    // SpareDelay after the last display or work-area change: a new spare panel, if a monitor
    // plugged in took the last one. Not while the switcher is open, as making a window may
    // still be slow (about 1 s right after a plug-in): the timer goes on and this waits until
    // it's closed. Also while paused, as the reread.
    private void MakeSpare()
    {
        if (_switcher != null)
        {
            return;
        }

        _spareTimer?.Stop();
        _overlays?.MakeSpare();
    }

    // RereadDelay after the last display or work-area change: the panels brought up to date now
    // if the monitors differ, rather than at the next Alt+Tab. With the switcher open, the timer goes
    // on and this waits until it's closed, so its panels never change under it (a work-area
    // change while it's open is left until then). Also while paused, so the panels are ready
    // when it goes on.
    private void ReadMonitorsAgain()
    {
        if (_switcher != null)
        {
            return;
        }

        _rereadTimer?.Stop();
        if (_overlays == null)
        {
            return;
        }

        long start = Stopwatch.GetTimestamp();
        _overlays.ReadMonitors(out bool changed);
        Console.WriteLine(
            $"{DateTime.Now:HH:mm:ss.fff} Monitors read again {RereadDelay.TotalSeconds:0} s after the last change: "
            + $"{(changed ? "they differed, the panels brought up to date as above" : "unchanged, the panels kept")} "
            + $"({Stopwatch.GetElapsedTime(start).TotalMilliseconds:0} ms).");
    }

    // The switcher shown again after a display change, on the monitors as they are now, each
    // panel with a window that was selected before (SwitcherLists.Reselect). The panels are
    // brought up to date when the monitors differ (Overlays.ReadMonitors).
    private void Reopen()
    {
        _reopenTimer?.Stop();
        if (_switcher is SwitcherLists before)
        {
            Open(before.IsFiltered, backward: false, posted: 0, before);
        }
    }

    // Asks the window to close, as its title bar's X does. The switcher stays open, and the
    // tile goes once the window is gone (CheckClosing); a window that asks "Save changes?"
    // first keeps its tile meanwhile.
    private void CloseWindow(WindowInfo? window, string cause)
    {
        if (window == null)
        {
            Console.WriteLine($"{cause}: no window to close.");
            return;
        }

        CloseRequest request = WindowCloser.Close(window.Handle, out int error);
        string result = request switch
        {
            CloseRequest.Sent => "asked it to close",
            CloseRequest.Elevated => "not closed: it runs as administrator, and Windows keeps OmniTab's messages from it",
            CloseRequest.Gone => "it was closed already",
            _ => $"FAILED, error {error}",
        };
        Console.WriteLine($"{cause}: close {Describe(window)}: {result}");
        if (request is CloseRequest.Sent or CloseRequest.Gone)
        {
            _closing[window.Handle] = window;
            _closeTimer?.Start();
        }
    }

    // Every CloseCheckInterval while a window asked to close still has a tile: once one is
    // gone, the switcher is laid out again without it.
    private void CheckClosing()
    {
        List<WindowInfo> gone = [];
        foreach (WindowInfo window in _closing.Values)
        {
            if (WindowCloser.IsGone(window.Handle))
            {
                gone.Add(window);
            }
        }

        foreach (WindowInfo window in gone)
        {
            _closing.Remove(window.Handle);
            Console.WriteLine($"Closed: {Describe(window)}");
        }

        if (_closing.Count == 0)
        {
            _closeTimer?.Stop();
        }

        if (gone.Count > 0 && _switcher is SwitcherLists switcher)
        {
            LayOutAgain(switcher);
        }
    }

    // After a window closed: the windows are read again, and the panels stay where they are,
    // each keeping its selected window, or its place when that window closed
    // (SwitcherLists.WithWindows), and the search stays. A panel left without tiles hides, or
    // says so (Overlays.Prepare). While the switcher waits to show again after a display
    // change, Reopen reads the windows anyway.
    private void LayOutAgain(SwitcherLists before)
    {
        if (_reopenTimer?.IsEnabled == true)
        {
            return;
        }

        Stopwatch timer = Stopwatch.StartNew();
        IReadOnlyList<WindowInfo> list = ProgramReader.AddTo(_mru.Arrange(WindowReader.ReadAll(_testProcess)));
        SwitcherLists switcher = before.WithWindows(list);
        LayOut(switcher);
        timer.Stop();
        string matching = switcher.IsSearching ? $", {switcher.Matches.Count} matching \"{switcher.Search}\"" : "";
        Console.WriteLine($"    Laid out again: {list.Count} windows{matching} ({timer.ElapsedMilliseconds} ms)");
        PrintPanels(switcher, switcher.Matches);
    }

    // The open switcher's panels laid out again for these lists, where they are: at once if
    // they show already; else the reveal timer shows them as usual.
    private void LayOut(SwitcherLists switcher)
    {
        _switcher = switcher;
        if (_overlays?.Prepare(switcher, PanelLook.For(_settings)) == true && _revealTimer?.IsEnabled != true)
        {
            _overlays.Reveal();
        }
    }

    private void ShowSelection(SwitcherLists switcher)
    {
        _overlays?.ShowSelection();
        Console.WriteLine($"> {DescribeSelected(switcher.Active)}");
    }

    private void CloseSwitcher()
    {
        _revealTimer?.Stop();
        _followTimer?.Stop();
        _reopenTimer?.Stop();
        _closeTimer?.Stop();
        _closing.Clear();
        _overlays?.Dismiss();
        _switcher = null;
    }

    private void SwitchTo(WindowInfo? target, string cause)
    {
        // The clock time, so a slow switch can be placed among the Alt+Tabs and display changes (To do 13).
        DateTime started = DateTime.Now;
        if (target == null)
        {
            Console.WriteLine($"{started:HH:mm:ss.fff} {cause}: no windows to switch to.");
            return;
        }

        SwitchResult switched = WindowSwitcher.SwitchTo(target.Handle);
        if (switched.Way is SwitchWay.Direct or SwitchWay.NotYetInFront or SwitchWay.HarmlessKey or SwitchWay.AttachThreadInput)
        {
            // Without waiting for Windows' event, so a fast next Alt+Tab has it first already.
            // Also when Windows said yes but the window's program hasn't taken the front yet.
            _mru.MoveToFront(target.Handle);
        }

        string result = switched.Way switch
        {
            SwitchWay.Direct => "SetForegroundWindow worked",
            SwitchWay.NotYetInFront => $"SetForegroundWindow said yes, but no window was in front after {WindowSwitcher.FrontWaitMilliseconds} ms",
            SwitchWay.HarmlessKey => "worked after a harmless key press",
            SwitchWay.AttachThreadInput => "worked only with AttachThreadInput",
            SwitchWay.Failed => $"FAILED; in front: {DescribeWindow(NativeMethods.GetForegroundWindow())}",
            _ => "the window was closed meanwhile",
        };
        string restored = switched.WasMinimized ? ", restore from minimized started" : "";
        string parts = switched.Parts.Length > 0 ? $": {switched.Parts}" : "";
        Console.WriteLine($"{started:HH:mm:ss.fff} {cause}: switch to {Describe(target)}: {result}{restored} ({switched.Milliseconds} ms{parts})");
    }

    private static string DescribeWindow(nint hwnd)
    {
        return hwnd == 0 ? "no window"
            : $"{NativeMethods.ReadText((buffer, size) => NativeMethods.GetWindowTextW(hwnd, buffer, size))}"
                + $"  [{NativeMethods.ReadText((buffer, size) => NativeMethods.GetClassNameW(hwnd, buffer, size))}]";
    }

    // posted: the Stopwatch timestamp of the command (Post), so the log says how long it waited;
    // 0 when shown again after a display change, which no command posted.
    // before: shown again after a display change, the switcher before it, whose search stays and
    // whose selected windows are selected again (SwitcherLists.Reselect); null at an Alt+Tab.
    // The log line splits the time into its parts, as the first Alt+Tab after plugging in a
    // monitor can take seconds (To do 11).
    private void Open(bool filtered, bool backward, long posted, SwitcherLists? before = null)
    {
        long start = Stopwatch.GetTimestamp();
        _reopenTimer?.Stop();

        // An event can come late, so the window in front is asked for.
        nint front = NativeMethods.GetForegroundWindow();
        if (front != 0)
        {
            _mru.MoveToFront(front);
        }

        IReadOnlyList<WindowInfo> windows = WindowReader.ReadAll(_testProcess);
        IReadOnlyList<WindowInfo> arranged = _mru.Arrange(windows);
        bool frontIsFirst = arranged.Count > 0 && new WindowFilter(windows).TileOf(front) == arranged[0].Handle;

        // The window in front itself (a dialog rather than its main window), if it has a tile.
        nint frontMonitor = frontIsFirst ? MonitorReader.OfWindow(front) : 0;
        long windowsRead = Stopwatch.GetTimestamp();

        // Only for the windows that get a tile, for the search.
        IReadOnlyList<WindowInfo> list = ProgramReader.AddTo(arranged);
        long programsRead = Stopwatch.GetTimestamp();
        IReadOnlyList<MonitorInfo> monitors = _overlays?.ReadMonitors() ?? MonitorReader.ReadAll();
        long monitorsRead = Stopwatch.GetTimestamp();
        SwitcherLists switcher = SwitcherLists.Open(list, monitors, _settings, filtered, MonitorReader.UnderCursor(), frontMonitor, frontIsFirst, backward);
        if (before != null)
        {
            if (before.HasTyped)
            {
                switcher = switcher.WithSearch(before.Search);
            }

            switcher.Reselect(before.SelectedWindows());
        }

        _switcher = switcher;
        if (_overlays != null && _overlays.Prepare(switcher, PanelLook.For(_settings)))
        {
            _revealTimer?.Start();
        }

        // Stopped first, so a new Alt+Tab while open starts it again.
        _followTimer?.Stop();
        if (switcher.FollowsMouse)
        {
            _followTimer?.Start();
        }

        long end = Stopwatch.GetTimestamp();
        string opened = before != null ? "Again after the display change"
            : $"{Hotkeys.Describe(filtered ? _settings.OwnWindowsKey : _settings.AllWindowsKey)}{(backward ? " with Shift" : "")}, "
                + (filtered ? "each monitor's own windows" : "all windows");

        // The monitors' time includes making the panels again, which logs its own line.
        static string Ms(long from, long to) => $"{Stopwatch.GetElapsedTime(from, to).TotalMilliseconds:0} ms";
        Console.WriteLine();
        Console.WriteLine(
            $"--- {DateTime.Now:HH:mm:ss.fff} {opened}: {list.Count} windows, used last first "
            + $"({windows.Count} top-level windows read in {Ms(start, windowsRead)}, their programs in {Ms(windowsRead, programsRead)}, "
            + $"monitors in {Ms(programsRead, monitorsRead)}, "
            + $"thumbnails made and {_overlays?.Count ?? 0} panels laid out in {Ms(monitorsRead, end)}; {Ms(start, end)} in all"
            + (posted != 0 ? $", after {Ms(posted, start)} waiting for the app's thread)" : ")"));
        if (list.Count > 0 && !frontIsFirst)
        {
            Console.WriteLine("    The window in front has no tile.");
        }

        if (switcher.IsSearching)
        {
            Console.WriteLine($"    {switcher.Matches.Count} match the search \"{switcher.Search}\".");
        }

        PrintPanels(switcher, switcher.Matches);
    }

    // The switcher's list with a > on the selected window; with the window filter, each panel's.
    private static void PrintPanels(SwitcherLists switcher, IReadOnlyList<WindowInfo> list)
    {
        if (!switcher.IsFiltered)
        {
            // One selection, shared by every panel.
            PrintList(list, switcher.Active?.Selection.Index ?? -1);
            return;
        }

        foreach (PanelList panel in switcher.Panels)
        {
            Console.WriteLine($"  On {Where(panel.Monitor)}{(panel.Windows.Count == 0 ? ": no windows" : ":")}");
            PrintList(panel.Windows, switcher.ShownSelection(panel));
        }
    }

    // The list with a > on the selected window.
    private static void PrintList(IReadOnlyList<WindowInfo> windows, int selected)
    {
        for (int i = 0; i < windows.Count; i++)
        {
            Console.WriteLine($"{(i == selected ? ">" : " ")} {i + 1,3}  {Describe(windows[i])}{ProgramOf(windows[i])}");
        }
    }

    private static string Where(MonitorInfo? monitor)
    {
        return monitor == null ? "no monitor"
            : monitor.IsPrimary ? "the primary monitor"
            : $"the monitor at {monitor.Bounds.X},{monitor.Bounds.Y}";
    }

    private static string Describe(WindowInfo window)
    {
        return $"{window.Title}  [{window.ClassName}]";
    }

    // The names the search finds the window's program by, for a tile's log line; "" for none.
    private static string ProgramOf(WindowInfo window)
    {
        string names = window.Program.Length == 0 || window.Program.Equals(window.ProgramFile, StringComparison.OrdinalIgnoreCase) ? window.ProgramFile
            : window.ProgramFile.Length == 0 ? window.Program
            : $"{window.Program}, {window.ProgramFile}";
        return names.Length > 0 ? $"  ({names})" : "";
    }

    // The panel's selected window with its place in the list.
    private static string DescribeSelected(PanelList? panel)
    {
        return panel?.Selected is WindowInfo window ? $"{panel.Selection.Index + 1,3}  {Describe(window)}" : "nothing (no windows)";
    }
}
