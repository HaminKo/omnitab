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
using System.Windows.Forms;
using Microsoft.Win32;
using OmniTab;
using OmniTab.Core;
using static GuiTest.NativeMethods;

namespace GuiTest;

/// <summary>One tile as UI Automation reads it: its place in the list, its title, where the title is on screen.</summary>
internal sealed record TileView(int Index, string Title, Rect Bounds, bool IsSelected);

/// <summary>One item of the open menu as UI Automation reads it: ticked, not greyed out, where it is on screen.</summary>
internal sealed record MenuItemView(bool IsTicked, bool IsEnabled, Rect Bounds);

/// <summary>A radio button or check box of the settings window as UI Automation reads it: picked or ticked, not greyed out.</summary>
internal sealed record ControlView(bool IsOn, bool IsEnabled);

/// <summary>
/// OmniTab's test copy: the OmniTab.exe next to this program (GuiTest.csproj puts it
/// there), started with <c>--gui-test</c> and this process's id, so it lists only the test's
/// windows and leaves the keyboard to the user's copy. Hidden; its console lines are kept
/// for the message when a check fails.
/// </summary>
internal sealed class TestedApp : IDisposable
{
    // Overlay.cs's title for the switcher's windows, one per monitor.
    private const string SwitcherTitle = "OmniTab switcher";

    // Overlay.cs's line on a panel without tiles: with the window filter on a monitor without
    // windows, and while searching when none match.
    private const string NoWindowsLine = "No windows on this monitor";
    private const string NoMatchLine = "No windows match";

    // The start of Overlay.cs's search line, before its space and the typed text.
    private const string SearchLabel = "Search:";

    // SettingsWindow.xaml's title.
    private const string SettingsTitle = "OmniTab settings";

    private const int KeptLines = 30;

    /// <summary>The OmniTab.exe next to this program, which the test starts.</summary>
    public static string ExePath { get; } = Path.Combine(AppContext.BaseDirectory, "OmniTab.exe");

    private readonly Process _process;
    private readonly ConcurrentQueue<string> _output = new();
    private bool _stopped;
    private int _settingsHandled;

    public TestedApp()
    {
        ProcessStartInfo start = new(ExePath)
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

    /// <summary>
    /// Deletes the test copy's settings file in %TEMP%\omnitab-gui, never the user's. Not while
    /// a test copy runs.
    /// </summary>
    public static void DeleteSettingsFile()
    {
        if (File.Exists(GuiTestContract.SettingsPath))
        {
            File.Delete(GuiTestContract.SettingsPath);
        }
    }

    /// <summary>
    /// The settings in the test copy's settings file; null while there's no file, it can't be
    /// read (being saved) or it holds no settings.
    /// </summary>
    public static Settings? SavedSettings()
    {
        try
        {
            // Sharing delete doesn't let the copy's save move its new file over it while it's
            // open: that save fails (measured: docs/research/gui-testing.md). So the steps read
            // it only after the copy has saved (Program.ClickSetting).
            using FileStream file = new(GuiTestContract.SettingsPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using StreamReader reader = new(file);
            Settings settings = Settings.Parse(reader.ReadToEnd(), out string? problem);
            return problem == null ? settings : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>
    /// The test copy's Start with Windows: the OmniTab.exe next to this program, in the test
    /// copy's own key (<see cref="GuiTestContract.RegistryKey"/>), which Windows never reads.
    /// </summary>
    public static Autostart Autostart { get; } = new(GuiTestContract.RegistryKey, ExePath);

    /// <summary>Deletes the test copy's registry key, never Windows' own.</summary>
    public static void DeleteRegistryKey()
    {
        Registry.CurrentUser.DeleteSubKeyTree(GuiTestContract.RegistryKey, throwOnMissingSubKey: false);
    }

    /// <summary>The OmniTab value in the test copy's Run key; null without one.</summary>
    public static string? RunValue()
    {
        return ReadValue(Autostart.RunKey) as string;
    }

    /// <summary>The OmniTab value in the test copy's Startup apps key; null without one.</summary>
    public static byte[]? StartupAppsValue()
    {
        return ReadValue(Autostart.StartupAppsKey) as byte[];
    }

    /// <summary>
    /// Writes what Task Manager's Startup apps writes to turn an entry off on this PC (01, then
    /// when), in the test copy's key (docs/research/startup-apps.md).
    /// </summary>
    public static void TurnOffInStartupApps()
    {
        byte[] value = new byte[12];
        value[0] = 1;
        BitConverter.GetBytes(DateTime.Now.ToFileTime()).CopyTo(value, 4);
        using RegistryKey startupApps = Registry.CurrentUser.CreateSubKey(Autostart.StartupAppsKey);
        startupApps.SetValue(Autostart.ValueName, value, RegistryValueKind.Binary);
    }

    /// <summary>
    /// Windows' own Run and Startup apps values for OmniTab, as text: the user's Start with
    /// Windows, which the test must leave as it was.
    /// </summary>
    public static string WindowsStartupValues()
    {
        Autostart windows = new(Autostart.WindowsKey, "");
        string run = ReadValue(windows.RunKey) as string ?? "none";
        string startupApps = ReadValue(windows.StartupAppsKey) is byte[] bytes ? Convert.ToHexString(bytes) : "none";
        return $"Run value {run}, Startup apps value {startupApps}";
    }

    public uint ProcessId => (uint)_process.Id;

    /// <summary>The test copy's last console lines, for a failed check's message.</summary>
    public IEnumerable<string> LastLines => _output;

    /// <summary>
    /// How many changes of a setting in its menu or its settings window the test copy has
    /// handled: it writes a line for each, "Settings: ... From the menu. ..." or "From the
    /// settings window.", after saving its settings file or failing to. Start with Windows
    /// writes none.
    /// </summary>
    public int SettingsHandled => Volatile.Read(ref _settingsHandled);

    /// <summary>
    /// Posts a command to the test copy's command window, as the keyboard hook would send it
    /// in the user's copy. Real keys would reach the user's copy or the window in front.
    /// </summary>
    public void Send(SwitchCommand command)
    {
        Post(GuiTestContract.CommandMessage, (nint)command, command.ToString());
    }

    /// <summary>
    /// Posts one Type command per character, in lower case, as the keyboard hook sends them for
    /// the keys typed while switching.
    /// </summary>
    public void Type(string text)
    {
        foreach (char typed in text)
        {
            Post(GuiTestContract.CommandMessage, (nint)SwitchCommand.Type, $"typing \"{typed}\"", typed);
        }
    }

    /// <summary>
    /// Posts settings to the test copy's command window, used from the next Alt+Tab on and
    /// not saved. Quicker than clicks on the menu for settings that change more than one thing.
    /// </summary>
    public void Send(Settings settings)
    {
        Post(GuiTestContract.SettingsMessage, GuiTestContract.ToMessage(settings), $"the settings \"{settings.Describe()}\"");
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

    /// <summary>Posts a click on the X of the tile at this place in the list, as <see cref="Click(int)"/> does.</summary>
    public void ClickClose(int tile)
    {
        Post(GuiTestContract.ClickMessage, tile, $"a click on tile {tile + 1}'s X", 1);
    }

    /// <summary>
    /// Posts that the test copy shows the tile at this place in the list with the mouse on its
    /// X, for a screenshot: its panels show nothing for the user's mouse.
    /// </summary>
    public void HoverClose(int tile)
    {
        Post(GuiTestContract.HoverMessage, tile, $"the mouse on tile {tile + 1}'s X", 1);
    }

    /// <summary>
    /// Posts a click on this item of the menu to the test copy's command window. The test
    /// copy has the tray icon's menu without the icon.
    /// </summary>
    public void Click(TrayMenuItem item)
    {
        Post(GuiTestContract.MenuMessage, (nint)item, $"the menu's {item}");
    }

    /// <summary>
    /// Posts to the test copy's command window that it opens its menu with the corner at this
    /// point on the primary monitor, without taking the front, or closes it. The test copy has
    /// no tray icon to click.
    /// </summary>
    public void ShowMenu(MenuShow show, System.Drawing.Point at)
    {
        Post(GuiTestContract.ShowMenuMessage, (nint)show, $"the menu's {show}", GuiTestContract.ToMessage(at.X, at.Y));
    }

    /// <summary>
    /// The open menu's windows, the menu's and the Look submenu's: the test copy's shown
    /// windows other than the switcher's and the settings window. None while it's closed.
    /// </summary>
    public List<nint> MenuWindows()
    {
        List<nint> found = [];
        EnumWindows((hwnd, _) =>
        {
            if (ProcessOf(hwnd) == ProcessId && IsWindowVisible(hwnd) && TitleOf(hwnd) is not (SwitcherTitle or SettingsTitle))
            {
                found.Add(hwnd);
            }

            return true;
        }, 0);
        return found;
    }

    /// <summary>The open menu's items by their text, the submenu's too while it's open; none while it's closed.</summary>
    public Dictionary<string, MenuItemView> MenuItems()
    {
        Dictionary<string, MenuItemView> items = [];
        foreach (nint window in MenuWindows())
        {
            try
            {
                AutomationElementCollection found = AutomationElement.FromHandle(window).FindAll(
                    TreeScope.Descendants,
                    new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.MenuItem));
                foreach (AutomationElement item in found)
                {
                    bool ticked = item.TryGetCurrentPattern(TogglePattern.Pattern, out object toggle)
                        && ((TogglePattern)toggle).Current.ToggleState == ToggleState.On;
                    items[item.Current.Name] = new MenuItemView(ticked, item.Current.IsEnabled, item.Current.BoundingRectangle);
                }
            }
            catch (ElementNotAvailableException)
            {
                // Closed while it was read: read again by the caller's wait.
            }
        }

        return items;
    }

    /// <summary>The test copy's settings windows, shown or not: one while it's open, none while it's closed.</summary>
    public List<nint> SettingsWindows()
    {
        List<nint> found = [];
        EnumWindows((hwnd, _) =>
        {
            if (ProcessOf(hwnd) == ProcessId && TitleOf(hwnd) == SettingsTitle)
            {
                found.Add(hwnd);
            }

            return true;
        }, 0);
        return found;
    }

    /// <summary>The shown settings window; 0 while it's closed.</summary>
    public nint SettingsWindow()
    {
        nint window = OwnWindow(0, SettingsTitle);
        return window != 0 && IsWindowVisible(window) ? window : 0;
    }

    /// <summary>The settings window's radio buttons and check boxes by their text; none while it's closed.</summary>
    public Dictionary<string, ControlView> SettingsControls()
    {
        Dictionary<string, ControlView> controls = [];
        try
        {
            foreach (AutomationElement control in SettingsElements())
            {
                bool on = control.TryGetCurrentPattern(SelectionItemPattern.Pattern, out object selection)
                    ? ((SelectionItemPattern)selection).Current.IsSelected
                    : control.TryGetCurrentPattern(TogglePattern.Pattern, out object toggle)
                        && ((TogglePattern)toggle).Current.ToggleState == ToggleState.On;
                controls[control.Current.Name] = new ControlView(on, control.Current.IsEnabled);
            }
        }
        catch (ElementNotAvailableException)
        {
            // Closed while it was read: read again by the caller's wait.
        }

        return controls;
    }

    /// <summary>
    /// Picks the settings window's radio button of this text, or ticks or unticks its check
    /// box, with UI Automation, as a click would, without the mouse.
    /// </summary>
    public void PickInSettings(string name)
    {
        AutomationElement control = SettingsElements().FirstOrDefault(found => found.Current.Name == name)
            ?? throw new CheckFailed($"The settings window has no \"{name}\"; {State()}");
        if (control.TryGetCurrentPattern(SelectionItemPattern.Pattern, out object selection))
        {
            ((SelectionItemPattern)selection).Select();
        }
        else
        {
            ((TogglePattern)control.GetCurrentPattern(TogglePattern.Pattern)).Toggle();
        }
    }

    /// <summary>
    /// The settings window's two hotkey lists by their automation name: the key each shows, as
    /// the list names it ("Tab", "`", "Off"); none while it's closed.
    /// </summary>
    public Dictionary<string, string> SettingsHotkeys()
    {
        Dictionary<string, string> keys = [];
        try
        {
            foreach (AutomationElement list in SettingsLists())
            {
                keys[list.Current.Name] = list.TryGetCurrentPattern(ValuePattern.Pattern, out object value)
                    ? ((ValuePattern)value).Current.Value
                    : ((SelectionPattern)list.GetCurrentPattern(SelectionPattern.Pattern)).Current.GetSelection().FirstOrDefault()?.Current.Name ?? "";
            }
        }
        catch (ElementNotAvailableException)
        {
            // Closed while it was read: read again by the caller's wait.
        }

        return keys;
    }

    /// <summary>
    /// Picks this key in the settings window's hotkey list of this automation name, with UI
    /// Automation as a click on the list and on the key would: opens it, selects the key, closes it.
    /// </summary>
    public void PickHotkey(string list, string key)
    {
        AutomationElement box = SettingsLists().FirstOrDefault(found => found.Current.Name == list)
            ?? throw new CheckFailed($"The settings window has no list \"{list}\"; {State()}");
        ExpandCollapsePattern expand = (ExpandCollapsePattern)box.GetCurrentPattern(ExpandCollapsePattern.Pattern);
        expand.Expand();
        AutomationElement? item = null;
        for (int wait = 0; wait < 20; wait++)
        {
            item = box.FindFirst(TreeScope.Descendants, new AndCondition(
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.ListItem),
                new PropertyCondition(AutomationElement.NameProperty, key)));
            if (item != null)
            {
                break;
            }

            Thread.Sleep(50);
        }

        if (item == null)
        {
            expand.Collapse();
            throw new CheckFailed($"The list \"{list}\" has no key \"{key}\"; {State()}");
        }

        ((SelectionItemPattern)item.GetCurrentPattern(SelectionItemPattern.Pattern)).Select();
        expand.Collapse();
    }

    /// <summary>Closes the settings window with UI Automation, as its close button would.</summary>
    public void CloseSettings()
    {
        nint window = SettingsWindow();
        if (window == 0)
        {
            throw new CheckFailed($"The settings window isn't open to close; {State()}");
        }

        ((WindowPattern)AutomationElement.FromHandle(window).GetCurrentPattern(WindowPattern.Pattern)).Close();
    }

    /// <summary>True once the test copy has ended.</summary>
    public bool HasEnded => _process.HasExited;

    /// <summary>The ended test copy's exit code.</summary>
    public int ExitCode => _process.ExitCode;

    /// <summary>
    /// The test copy's command window, or 0 until it's made. The user's copy has none, but a
    /// window of the same title is looked past if it isn't this copy's.
    /// </summary>
    public nint CommandWindow()
    {
        return OwnWindow(HWND_MESSAGE, GuiTestContract.WindowTitle);
    }

    /// <summary>
    /// Posts WM_DISPLAYCHANGE to the test copy's display watcher, as Windows sends it when a
    /// monitor is plugged in or out; the monitors stay as they are.
    /// </summary>
    public void SendDisplayChange()
    {
        if (!PostMessageW(DisplayWatcher("a display change"), WM_DISPLAYCHANGE, 0, 0))
        {
            throw new CheckFailed($"Windows refused to post a display change to OmniTab's display watcher; {State()}");
        }
    }

    /// <summary>
    /// Has the test copy take a display change at which every monitor counts as new
    /// (<see cref="GuiTestContract.NewMonitorsMessage"/>), so each gets a new panel, the first
    /// the spare, as at a real plug-in; the monitors stay as they are.
    /// </summary>
    public void SendNewMonitorsChange()
    {
        Post(GuiTestContract.NewMonitorsMessage, 0, "a display change with every monitor new");
    }

    /// <summary>
    /// Sends WM_SETTINGCHANGE with SPI_SETWORKAREA to the test copy's display watcher, as Windows
    /// does when the taskbar changes a monitor's work area; the work areas stay as they are.
    /// Sent, not posted: Windows refuses to post it (error 1159, ERROR_MESSAGE_SYNC_ONLY).
    /// </summary>
    public void SendWorkAreaChange()
    {
        if (SendMessageTimeoutW(DisplayWatcher("a work-area change"), WM_SETTINGCHANGE, SPI_SETWORKAREA, 0, SMTO_ABORTIFHUNG, 1000, out _) == 0)
        {
            throw new CheckFailed($"OmniTab's display watcher didn't take a work-area change within 1 s; {State()}");
        }
    }

    private nint DisplayWatcher(string what)
    {
        // A top-level window, hidden; the user's copy has one of the same title.
        nint watcher = OwnWindow(0, GuiTestContract.DisplayWatcherTitle);
        if (watcher == 0)
        {
            throw new CheckFailed($"OmniTab's display watcher isn't there for {what}; {State()}");
        }

        return watcher;
    }

    /// <summary>The switcher's windows, one per monitor, shown or not; none before they're made.</summary>
    public List<nint> Switchers()
    {
        List<nint> found = [];
        EnumWindows((hwnd, _) =>
        {
            if (ProcessOf(hwnd) == ProcessId && TitleOf(hwnd) == SwitcherTitle)
            {
                found.Add(hwnd);
            }

            return true;
        }, 0);
        return found;
    }

    public List<nint> ShownSwitchers()
    {
        return Switchers().Where(IsWindowVisible).ToList();
    }

    /// <summary>
    /// The test copy's spare panel, hidden and without a monitor until one plugged in takes it
    /// (it then has the switcher's title); one at most.
    /// </summary>
    public List<nint> Spares()
    {
        List<nint> found = [];
        EnumWindows((hwnd, _) =>
        {
            if (ProcessOf(hwnd) == ProcessId && TitleOf(hwnd) == GuiTestContract.SpareTitle)
            {
                found.Add(hwnd);
            }

            return true;
        }, 0);
        return found;
    }

    /// <summary>The switcher's window on the primary monitor, shown or not; 0 when there's none.</summary>
    public nint Switcher()
    {
        return SwitcherOn(Screen.PrimaryScreen);
    }

    /// <summary>
    /// The switcher's window on this monitor, shown or not: the one whose middle is on it (a
    /// hidden one stays on its monitor: in its corner before it's first shown, centred after);
    /// 0 when there's none.
    /// </summary>
    public nint SwitcherOn(Screen? screen)
    {
        return screen == null ? 0 : Switchers().FirstOrDefault(panel => ScreenOf(panel)?.DeviceName == screen.DeviceName);
    }

    /// <summary>The monitor a switcher's window is on: the one its middle is on; null for none.</summary>
    public static Screen? ScreenOf(nint panel)
    {
        if (!GetWindowRect(panel, out RECT rect))
        {
            return null;
        }

        int x = (rect.Left + rect.Right) / 2;
        int y = (rect.Top + rect.Bottom) / 2;
        return Screen.AllScreens.FirstOrDefault(screen => screen.Bounds.Contains(x, y));
    }

    /// <summary>The switcher's window on the monitor the mouse is on; 0 when there's none.</summary>
    public nint SwitcherUnderCursor()
    {
        return SwitcherOn(Screen.FromPoint(Cursor.Position));
    }

    /// <summary>True while any panel shows.</summary>
    public bool IsSwitcherShown()
    {
        return ShownSwitchers().Count > 0;
    }

    /// <summary>
    /// A shown panel's tiles (<see cref="Tiles(nint)"/>): the primary monitor's, else the
    /// first shown; none while the switcher is hidden.
    /// </summary>
    public List<TileView> Tiles()
    {
        return Tiles(ShownPanel());
    }

    /// <summary>A shown panel: the primary monitor's, else the first shown; 0 while the switcher is hidden.</summary>
    public nint ShownPanel()
    {
        nint primary = Switcher();
        return primary != 0 && IsWindowVisible(primary) ? primary : ShownSwitchers().FirstOrDefault();
    }

    /// <summary>
    /// A shown panel's tiles in the list's order, read through UI Automation from the titles'
    /// automation ids; none while it's hidden.
    /// </summary>
    public List<TileView> Tiles(nint switcher)
    {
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

    /// <summary>Whether a shown panel says its monitor has no windows (the window filter).</summary>
    public static bool SaysNoWindows(nint switcher)
    {
        return LineOf(switcher) == NoWindowsLine;
    }

    /// <summary>Whether a shown panel says none of its windows match the search.</summary>
    public static bool SaysNoMatch(nint switcher)
    {
        return LineOf(switcher) == NoMatchLine;
    }

    /// <summary>The line a shown panel shows instead of tiles; null for none.</summary>
    public static string? LineOf(nint switcher)
    {
        return TextOf(switcher, GuiTestContract.NoWindowsId);
    }

    /// <summary>
    /// The text a shown panel's search line shows after "Search: "; null without the
    /// line, the whole line without that start.
    /// </summary>
    public static string? SearchOf(nint switcher)
    {
        string? line = TextOf(switcher, GuiTestContract.SearchLineId);
        if (line == null || !line.StartsWith(SearchLabel, StringComparison.Ordinal))
        {
            return line;
        }

        // UI Automation might leave out the label's last space when nothing follows it.
        string text = line[SearchLabel.Length..];
        return text.StartsWith(' ') ? text[1..] : text;
    }

    // The text of a shown panel's element with this automation id; null for none.
    private static string? TextOf(nint switcher, string automationId)
    {
        if (switcher == 0 || !IsWindowVisible(switcher))
        {
            return null;
        }

        PropertyCondition id = new(AutomationElement.AutomationIdProperty, automationId);
        return AutomationElement.FromHandle(switcher).FindFirst(TreeScope.Descendants, id)?.Current.Name;
    }

    /// <summary>The switcher's state in words, for a failed check's message.</summary>
    public string State()
    {
        if (_process.HasExited)
        {
            return $"OmniTab's test copy ended with exit code {_process.ExitCode}";
        }

        int shown = ShownSwitchers().Count;
        if (shown == 0)
        {
            return "the switcher is hidden";
        }

        string panels = $"{shown} panels shown on {Screen.AllScreens.Length} monitors";
        nint panel = ShownPanel();
        string where = ScreenOf(panel) is Screen screen ? Program.Where(screen) : "no monitor";
        List<TileView> tiles = Tiles(panel);
        return tiles.Count == 0 ? $"{panels}; the one on {where} shows no tiles"
            : $"{panels}; the tiles of the one on {where}: "
                + string.Join(", ", tiles.Select(tile => $"{tile.Index + 1} \"{tile.Title}\"{(tile.IsSelected ? " (selected)" : "")}"));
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

    // The test copy's window of this title under this parent (0: a top-level window); 0 until
    // it's made. Another process's window of the same title is looked past.
    private nint OwnWindow(nint parent, string title)
    {
        nint window = 0;
        while (true)
        {
            window = FindWindowExW(parent, window, null, title);
            if (window == 0 || ProcessOf(window) == ProcessId)
            {
                return window;
            }
        }
    }

    private void Post(int message, nint wParam, string what, nint lParam = 0)
    {
        nint window = CommandWindow();
        if (window == 0)
        {
            throw new CheckFailed($"OmniTab's command window isn't there for {what}; {State()}");
        }

        PostMessageW(window, message, wParam, lParam);
    }

    private void Keep(string? line)
    {
        if (line == null)
        {
            return;
        }

        _output.Enqueue(line);
        if (line.StartsWith("Settings: ", StringComparison.Ordinal)
            && (line.Contains(" From the menu.", StringComparison.Ordinal) || line.Contains(" From the settings window.", StringComparison.Ordinal)))
        {
            Interlocked.Increment(ref _settingsHandled);
        }

        while (_output.Count > KeptLines && _output.TryDequeue(out _))
        {
        }
    }

    // The shown settings window's radio buttons and check boxes; none while it's closed.
    private List<AutomationElement> SettingsElements()
    {
        nint window = SettingsWindow();
        if (window == 0)
        {
            return [];
        }

        OrCondition controls = new(
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.RadioButton),
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.CheckBox));
        return [.. AutomationElement.FromHandle(window).FindAll(TreeScope.Descendants, controls).Cast<AutomationElement>()];
    }

    // The shown settings window's drop-down lists, the hotkeys'; none while it's closed.
    private List<AutomationElement> SettingsLists()
    {
        nint window = SettingsWindow();
        if (window == 0)
        {
            return [];
        }

        return [.. AutomationElement.FromHandle(window).FindAll(
            TreeScope.Descendants,
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.ComboBox)).Cast<AutomationElement>()];
    }

    // The OmniTab value in this key under HKEY_CURRENT_USER; null without one.
    private static object? ReadValue(string key)
    {
        using RegistryKey? opened = Registry.CurrentUser.OpenSubKey(key);
        return opened?.GetValue(Autostart.ValueName);
    }
}
