using System;
using System.IO;
using System.Windows.Interop;
using OmniTab.Core;
using static OmniTab.NativeMethods;

namespace OmniTab;

/// <summary>
/// What the GUI test (src/GuiTest) and OmniTab's test copy agree on. The test starts that
/// copy with <c>--gui-test PID</c>: it runs beside the user's OmniTab, without the keyboard
/// hook, and lists only the windows of the test's process.
/// </summary>
public static class GuiTestContract
{
    /// <summary>The test copy's one-copy lock; the user's copy has its own.</summary>
    public const string LockName = @"Local\OmniTab-gui-test";

    /// <summary>The title of the test copy's hidden message-only window, which takes the commands.</summary>
    public const string WindowTitle = "OmniTab GUI test";

    /// <summary>
    /// WM_APP + 1, posted to that window with a <see cref="SwitchCommand"/> as wParam, and for
    /// <see cref="SwitchCommand.Type"/> the character typed as lParam: runs
    /// the command as if the keyboard hook had sent it.
    /// </summary>
    public const int CommandMessage = 0x8001;

    /// <summary>
    /// WM_APP + 2, posted to that window with a tile's place in the list as wParam: a click on
    /// that tile, or with 1 as lParam on its X. Posted mouse messages reach WPF only now and
    /// then, depending on where the real mouse is (docs/research/gui-testing.md).
    /// </summary>
    public const int ClickMessage = 0x8002;

    /// <summary>
    /// WM_APP + 3, posted to that window with settings as wParam (<see cref="ToMessage"/>):
    /// the test copy uses them from the next Alt+Tab on, without saving them in its
    /// <see cref="SettingsPath"/>.
    /// </summary>
    public const int SettingsMessage = 0x8003;

    /// <summary>
    /// WM_APP + 4, posted to that window with a <see cref="TrayMenuItem"/> as wParam: clicks
    /// that item of the menu, which the test copy has without a tray icon.
    /// </summary>
    public const int MenuMessage = 0x8004;

    /// <summary>
    /// WM_APP + 5, posted to that window with a <see cref="MenuShow"/> as wParam and a point on
    /// the primary monitor, in pixels, as lParam (<see cref="ToMessage(int, int)"/>): opens the
    /// menu with its corner there, without taking the front, or closes it.
    /// </summary>
    public const int ShowMenuMessage = 0x8005;

    /// <summary>
    /// WM_APP + 6, posted to that window with a tile's place in the list as wParam, and 1 as
    /// lParam for its X: shows that tile as under the mouse, or with the mouse on its X, for a
    /// screenshot. The test copy's panels show nothing for the user's mouse.
    /// </summary>
    public const int HoverMessage = 0x8006;

    /// <summary>
    /// WM_APP + 7, posted to that window: a display change at which every monitor counts as
    /// new, so each gets a new panel, the first the spare. The test's fake WM_DISPLAYCHANGE
    /// leaves the monitors as they are, which an open switcher stays open through; this one
    /// hides it and shows it again, as a real plug-in does.
    /// </summary>
    public const int NewMonitorsMessage = 0x8007;

    /// <summary>
    /// The title of the hidden spare panel, made before a monitor is plugged in (To do 13); the
    /// monitor that takes it gives it the panels' title.
    /// </summary>
    public const string SpareTitle = "OmniTab spare panel";

    /// <summary>
    /// The title of the hidden window that takes WM_DISPLAYCHANGE (<see cref="DisplayWatcher"/>),
    /// in the user's copy and the test copy alike; the test posts a fake one to its copy's.
    /// </summary>
    public const string DisplayWatcherTitle = "OmniTab display watcher";

    /// <summary>
    /// The automation id of the line on a panel without tiles: "No windows on this monitor"
    /// (the window filter) or "No windows match" (a search).
    /// </summary>
    public const string NoWindowsId = "NoWindows";

    /// <summary>
    /// The automation id of the line at the top of a panel once a key was typed in a switch:
    /// "Search titles: " and the text, cut at its start with "…" when long.
    /// </summary>
    public const string SearchLineId = "SearchLine";

    /// <summary>The ItemStatus of the selected tile's title; the others have none.</summary>
    public const string SelectedStatus = "selected";

    /// <summary>
    /// The test copy's settings file, <c>%TEMP%\omnitab-gui\settings.json</c>, read at its start
    /// and saved by its menu, as the user's copy does with the user's file, which the test copy
    /// never reads or writes.
    /// </summary>
    public static string SettingsPath { get; } = Path.Combine(Path.GetTempPath(), "omnitab-gui", "settings.json");

    /// <summary>
    /// The key under HKEY_CURRENT_USER that stands in for Windows' own
    /// (<see cref="Autostart.WindowsKey"/>) in the test copy's Start with Windows, with Run and
    /// Explorer\StartupApproved\Run below it as there. Windows never reads it.
    /// </summary>
    public const string RegistryKey = @"Software\OmniTab-gui-test";

    /// <summary>
    /// The settings as <see cref="SettingsMessage"/>'s wParam: one bit for each of the first
    /// three, two for the background and two for the colours.
    /// </summary>
    public static nint ToMessage(Settings settings)
    {
        return (settings.Monitors == MonitorMode.Active ? 1 : 0)
            | (settings.ActiveMonitor == ActiveMonitorMode.Foreground ? 2 : 0)
            | (settings.OnlyWindowsOnThisMonitor ? 4 : 0)
            | ((nint)settings.Background << 3)
            | ((nint)settings.Colours << 5);
    }

    /// <summary>The settings in <see cref="SettingsMessage"/>'s wParam.</summary>
    public static Settings FromMessage(nint wParam)
    {
        return new Settings
        {
            Monitors = (wParam & 1) != 0 ? MonitorMode.Active : MonitorMode.All,
            ActiveMonitor = (wParam & 2) != 0 ? ActiveMonitorMode.Foreground : ActiveMonitorMode.Cursor,
            OnlyWindowsOnThisMonitor = (wParam & 4) != 0,
            Background = (PanelBackground)((wParam >> 3) & 3),
            Colours = (PanelColours)((wParam >> 5) & 3),
        };
    }

    /// <summary>A point as <see cref="ShowMenuMessage"/>'s lParam: x in the low 16 bits, y in the high, each signed.</summary>
    public static nint ToMessage(int x, int y)
    {
        return (nint)(uint)((ushort)(short)x | ((ushort)(short)y << 16));
    }

    /// <summary>The point in <see cref="ShowMenuMessage"/>'s lParam.</summary>
    public static (int X, int Y) PointFromMessage(nint lParam)
    {
        return ((short)(lParam & 0xFFFF), (short)((lParam >> 16) & 0xFFFF));
    }

    /// <summary>The automation id of the title of the tile at this place in the list.</summary>
    public static string TileId(int index)
    {
        return $"Tile{index + 1}";
    }
}

/// <summary>What <see cref="GuiTestContract.ShowMenuMessage"/> does with the menu.</summary>
public enum MenuShow
{
    Close,
    Open,

    /// <summary>Opens it with the Look submenu open too.</summary>
    OpenWithLook,
}

/// <summary>
/// The test copy's hidden message-only window: the GUI test posts the switcher's commands,
/// clicks and hovers to it instead of pressing keys and moving the mouse, which would reach
/// the window in front and move the user's mouse; settings for a check; and the clicks on the
/// menu, which has no tray icon there, and its opening and closing; and a display change at
/// which every monitor counts as new.
/// </summary>
internal sealed class GuiTestWindow : IDisposable
{
    private readonly Action<SwitchCommand, char> _onCommand;
    private readonly Action<int, bool> _onClick;
    private readonly Action<int, bool> _onHover;
    private readonly Action<Settings> _onSettings;
    private readonly Action<TrayMenuItem> _onMenu;
    private readonly Action<MenuShow, int, int> _onShowMenu;
    private readonly Action _onNewMonitors;
    private readonly HwndSource _source;

    /// <param name="onCommand">Runs a posted command, with the character typed ('\0' but for <see cref="SwitchCommand.Type"/>).</param>
    /// <param name="onClick">Clicks the tile at this place in the list, or its X (true).</param>
    /// <param name="onHover">Shows the tile at this place in the list as under the mouse, or with the mouse on its X (true).</param>
    /// <param name="onSettings">Uses these settings.</param>
    /// <param name="onMenu">Clicks this menu item.</param>
    /// <param name="onShowMenu">Opens the menu at this point, or closes it.</param>
    /// <param name="onNewMonitors">A display change at which every monitor counts as new.</param>
    public GuiTestWindow(
        Action<SwitchCommand, char> onCommand,
        Action<int, bool> onClick,
        Action<int, bool> onHover,
        Action<Settings> onSettings,
        Action<TrayMenuItem> onMenu,
        Action<MenuShow, int, int> onShowMenu,
        Action onNewMonitors)
    {
        _onCommand = onCommand;
        _onClick = onClick;
        _onHover = onHover;
        _onSettings = onSettings;
        _onMenu = onMenu;
        _onShowMenu = onShowMenu;
        _onNewMonitors = onNewMonitors;
        _source = new HwndSource(new HwndSourceParameters(GuiTestContract.WindowTitle)
        {
            ParentWindow = HWND_MESSAGE,
            WindowStyle = 0,
        });
        _source.AddHook(WndProc);
    }

    public void Dispose()
    {
        _source.Dispose();
    }

    private nint WndProc(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
    {
        if (msg == GuiTestContract.CommandMessage && Enum.IsDefined((SwitchCommand)(int)wParam))
        {
            handled = true;
            SwitchCommand command = (SwitchCommand)(int)wParam;
            _onCommand(command, command == SwitchCommand.Type ? (char)lParam : '\0');
        }
        else if (msg == GuiTestContract.ClickMessage)
        {
            handled = true;
            _onClick((int)wParam, lParam == 1);
        }
        else if (msg == GuiTestContract.HoverMessage)
        {
            handled = true;
            _onHover((int)wParam, lParam == 1);
        }
        else if (msg == GuiTestContract.SettingsMessage)
        {
            handled = true;
            _onSettings(GuiTestContract.FromMessage(wParam));
        }
        else if (msg == GuiTestContract.MenuMessage && Enum.IsDefined((TrayMenuItem)(int)wParam))
        {
            handled = true;
            _onMenu((TrayMenuItem)(int)wParam);
        }
        else if (msg == GuiTestContract.ShowMenuMessage && Enum.IsDefined((MenuShow)(int)wParam))
        {
            handled = true;
            (int x, int y) = GuiTestContract.PointFromMessage(lParam);
            _onShowMenu((MenuShow)(int)wParam, x, y);
        }
        else if (msg == GuiTestContract.NewMonitorsMessage)
        {
            handled = true;
            _onNewMonitors();
        }

        return 0;
    }
}
