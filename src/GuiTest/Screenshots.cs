using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using OmniTab;
using OmniTab.Core;
using static GuiTest.Checks;
using static GuiTest.NativeMethods;

namespace GuiTest;

/// <summary>
/// The screenshots, <c>dotnet run --project src/GuiTest -- screenshots [name]</c>: the
/// switcher over the test's windows and backdrop, each cropped to the panel with a margin of
/// backdrop and saved as a PNG in the temp folder. For Claude to see a change to the look.
/// </summary>
internal static class Screenshots
{
    /// <summary>
    /// The screens, in the order they're taken. "scale": the panel on a monitor at another
    /// scale than the primary's, first, so it's that panel's first showing (the one WPF lays
    /// out at the primary's scale, docs/research/overlay.md); skipped without such a monitor.
    /// "switcher" and "minimized": the primary monitor's panel; "hover": the same with tile 2
    /// under the mouse, the mouse on its X. "empty": with the window filter,
    /// the panel of the first monitor that isn't the primary, which has none of the test's
    /// windows; skipped with one monitor. "search" and "search-none": the primary monitor's
    /// panel after typing "window 2" (one tile under the search line) and "window x" (no match,
    /// To do 14). "light" and "blurred": the primary monitor's panel in
    /// light colours, and with a blurred background in dark colours. "menu" and "menu-light":
    /// the tray menu with its Look submenu open, on the primary monitor, dark and light.
    /// "settings" and "settings-light": the settings window, on the primary monitor, dark, and
    /// light after a change to Light while it was open (so its title bar shows that it follows).
    /// </summary>
    public static readonly IReadOnlyList<string> Names =
        ["scale", "switcher", "minimized", "hover", "empty", "search", "search-none", "light", "blurred", "menu", "menu-light", "settings", "settings-light"];

    // Of backdrop around the panel, in pixels, so its rounded corners show.
    private const int Margin = 16;

    // The test window minimized and selected in "minimized".
    private const int Minimized = 4;

    // The tile with the mouse on its X in "hover": not the selected one, so its hover
    // background shows too.
    private const int Hovered = 2;

    // A margin for the panel to be drawn after it shows: without any wait the pictures were
    // the same (3 runs, docs/research/gui-testing.md).
    private static readonly TimeSpan Drawn = TimeSpan.FromMilliseconds(200);

    /// <summary>Where they're saved: %TEMP%\omnitab-gui, never the repo.</summary>
    public static string Folder { get; } = Path.Combine(Path.GetTempPath(), "omnitab-gui");

    /// <summary>
    /// The work areas the named screens need a backdrop on: the primary monitor's, where the
    /// test's windows are, and for "scale" and "empty" their monitors'.
    /// </summary>
    public static List<Rectangle> BackdropAreas(IReadOnlyCollection<string> names)
    {
        List<Rectangle> areas = [(Screen.PrimaryScreen ?? throw new InvalidOperationException("There's no primary monitor.")).WorkingArea];
        if (names.Contains("scale") && OtherScale() is Screen other)
        {
            areas.Add(other.WorkingArea);
        }

        if (names.Contains("empty") && NotPrimary() is Screen empty && !areas.Contains(empty.WorkingArea))
        {
            areas.Add(empty.WorkingArea);
        }

        return areas;
    }

    /// <summary>Takes the named screens, in the order of <see cref="Names"/>.</summary>
    public static void Take(TestedApp app, TestWindows windows, IReadOnlyCollection<string> names)
    {
        Directory.CreateDirectory(Folder);
        foreach (string name in Names)
        {
            if (!names.Contains(name))
            {
                continue;
            }

            Screen? screen = name switch
            {
                "scale" => OtherScale(),
                "empty" => NotPrimary(),
                _ => Screen.PrimaryScreen,
            };
            if (screen == null)
            {
                Console.WriteLine(name == "scale"
                    ? $"\"{name}\" skipped: no monitor has another scale than the primary's."
                    : $"\"{name}\" skipped: there's only one monitor.");
                continue;
            }

            Settings? settings = SettingsFor(name);
            if (settings != null)
            {
                app.Send(settings);
            }

            if (name.StartsWith("menu", StringComparison.Ordinal))
            {
                TakeMenu(app, name, screen);
                app.Send(new Settings());
                continue;
            }

            if (name.StartsWith("settings", StringComparison.Ordinal))
            {
                TakeSettings(app, name, screen);
                app.Send(new Settings());
                continue;
            }

            if (name == "minimized")
            {
                nint window = windows.Handles[Minimized - 1];
                ShowWindowAsync(window, SW_SHOWMINNOACTIVE);
                WaitUntil($"test window {Minimized} is minimized", () => IsIconic(window), () => "it isn't");
            }

            // "empty" opens with the window filter, as the own-windows hotkey does.
            app.Send(name == "empty" ? SwitchCommand.OpenFilteredForward : SwitchCommand.OpenForward);
            WaitUntil($"\"{name}\": Alt+Tab shows the switcher", app.IsSwitcherShown, app.State);
            if (name == "empty")
            {
                WaitUntil(
                    $"with the window filter, the panel on {Program.Where(screen)} says \"No windows on this monitor\"",
                    () => TestedApp.SaysNoWindows(app.SwitcherOn(screen)),
                    app.State);
            }
            else if (name == "minimized")
            {
                List<TileView> tiles = Program.WaitForTiles(app);
                int target = Program.TileOf(app, tiles, Minimized);
                while (Program.SelectedIndex(app) != target)
                {
                    Program.MoveAndCheck(app, SwitchCommand.Forward, (Program.SelectedIndex(app) + 1) % tiles.Count, "Tab selects the next tile");
                }
            }
            else if (name.StartsWith("search", StringComparison.Ordinal))
            {
                Program.WaitForTiles(app);
                string typed = name == "search" ? "window 2" : "window x";
                app.Type(typed);
                WaitUntil(
                    $"\"{name}\": typing \"{typed}\" leaves {(name == "search" ? "test window 2's tile" : "no tile")} under the search line",
                    () => TestedApp.SearchOf(app.SwitcherOn(screen)) == typed
                        && app.Tiles(app.SwitcherOn(screen)).Count == (name == "search" ? 1 : 0),
                    app.State);
            }
            else
            {
                Program.WaitForTiles(app);
                Program.CheckSelected(app, 0, "tile 1 is selected");
                if (name == "hover")
                {
                    app.HoverClose(Hovered - 1);
                }
            }

            Thread.Sleep(Drawn);
            bool found = GetWindowRect(app.SwitcherOn(screen), out RECT panel);
            Save(
                name,
                found ? Rectangle.FromLTRB(panel.Left - Margin, panel.Top - Margin, panel.Right + Margin, panel.Bottom + Margin) : Rectangle.Empty,
                screen,
                found ? "the panel and its margin" : "the panel (its window is gone)");
            app.Send(SwitchCommand.Cancel);
            WaitUntil("Esc hides the switcher", () => !app.IsSwitcherShown(), app.State);
            Program.CheckFrontNotTaken(app, "the window in front is still the same");
            if (settings != null)
            {
                app.Send(new Settings());
            }
        }
    }

    // The settings a screen is taken with; null for the defaults.
    private static Settings? SettingsFor(string name)
    {
        return name switch
        {
            "light" => new Settings { Colours = PanelColours.Light },
            "blurred" => new Settings { Background = PanelBackground.Blurred, Colours = PanelColours.Dark },
            "menu" => new Settings { Colours = PanelColours.Dark },
            "menu-light" => new Settings { Colours = PanelColours.Light },
            "settings" => new Settings { Colours = PanelColours.Dark },
            "settings-light" => new Settings { Colours = PanelColours.Dark },
            _ => null,
        };
    }

    // The first monitor whose scale isn't the primary's; null when they all have the same.
    private static Screen? OtherScale()
    {
        Screen? primary = Screen.PrimaryScreen;
        return primary == null ? null : Screen.AllScreens.FirstOrDefault(screen => DpiOf(screen) != DpiOf(primary));
    }

    // The first monitor that isn't the primary; null with one monitor.
    private static Screen? NotPrimary()
    {
        return Screen.AllScreens.FirstOrDefault(screen => !screen.Primary);
    }

    private static uint DpiOf(Screen screen)
    {
        POINT middle = new() { X = screen.Bounds.X + (screen.Bounds.Width / 2), Y = screen.Bounds.Y + (screen.Bounds.Height / 2) };
        return GetDpiForMonitor(MonitorFromPoint(middle, MONITOR_DEFAULTTONEAREST), MDT_EFFECTIVE_DPI, out uint dpi, out _) == 0 ? dpi : 0;
    }

    // The menu and its Look submenu, opened by the test at Program.MenuPoint, with their
    // windows' room for the shadow around them.
    private static void TakeMenu(TestedApp app, string name, Screen screen)
    {
        app.ShowMenu(MenuShow.OpenWithLook, Program.MenuPoint());
        WaitUntil(
            $"\"{name}\": the menu and its Look submenu open",
            () => app.MenuWindows().Count == 2 && app.MenuItems().ContainsKey("Light"),
            () => $"{app.MenuWindows().Count} menu windows; {app.State()}");
        Thread.Sleep(Drawn);
        Rectangle box = Rectangle.Empty;
        foreach (nint window in app.MenuWindows())
        {
            if (GetWindowRect(window, out RECT rect))
            {
                Rectangle bounds = Rectangle.FromLTRB(rect.Left, rect.Top, rect.Right, rect.Bottom);
                box = box.IsEmpty ? bounds : Rectangle.Union(box, bounds);
            }
        }

        Save(name, box, screen, "the menu and its submenu");
        app.ShowMenu(MenuShow.Close, Program.MenuPoint());
        WaitUntil("the menu closes", () => app.MenuWindows().Count == 0, () => $"{app.MenuWindows().Count} menu windows");
        Program.CheckFrontNotTaken(app, "the window in front is still the same");
    }

    // The settings window, opened by the menu's item on the mouse's monitor, moved by the test
    // to the middle of this monitor's work area and above the backdrop, with a margin of
    // backdrop. Its title bar shows as not in front: the test copy's window doesn't take it.
    private static void TakeSettings(TestedApp app, string name, Screen screen)
    {
        app.Click(TrayMenuItem.Settings);
        WaitUntil($"\"{name}\": the settings window opens", () => app.SettingsWindow() != 0, app.State);
        nint window = app.SettingsWindow();
        if (name == "settings-light")
        {
            app.Send(new Settings { Colours = PanelColours.Light });
        }

        // Twice: on a monitor at another scale WPF resizes it once it's there.
        RECT rect = default;
        for (int i = 0; i < 2; i++)
        {
            GetWindowRect(window, out rect);
            Rectangle area = screen.WorkingArea;
            int x = area.Left + ((area.Width - (rect.Right - rect.Left)) / 2);
            int y = area.Top + ((area.Height - (rect.Bottom - rect.Top)) / 2);
            SetWindowPos(window, HWND_TOPMOST, x, y, 0, 0, SWP_NOSIZE | SWP_NOACTIVATE);
            Thread.Sleep(Drawn);
        }

        bool found = GetWindowRect(window, out rect);
        Save(
            name,
            found ? Rectangle.FromLTRB(rect.Left - Margin, rect.Top - Margin, rect.Right + Margin, rect.Bottom + Margin) : Rectangle.Empty,
            screen,
            "the settings window and its margin");
        app.CloseSettings();
        WaitUntil("the settings window closes", () => app.SettingsWindows().Count == 0, () => $"{app.SettingsWindows().Count} settings windows");
        Program.CheckFrontNotTaken(app, "the window in front is still the same");
    }

    // This part of the screen as it shows, only over the backdrop: elsewhere the user's
    // windows would show through a see-through panel.
    private static void Save(string name, Rectangle box, Screen screen, string what)
    {
        Rectangle backdrop = screen.WorkingArea;
        Check(
            !box.IsEmpty && backdrop.Contains(box),
            $"{what} are over the backdrop",
            $"{what}: {box}; backdrop {backdrop}");
        using Bitmap picture = new(box.Width, box.Height, PixelFormat.Format24bppRgb);
        using (Graphics graphics = Graphics.FromImage(picture))
        {
            graphics.CopyFromScreen(box.Location, Point.Empty, box.Size);
        }

        string path = Path.Combine(Folder, name + ".png");
        picture.Save(path, ImageFormat.Png);
        Console.WriteLine($"saved {path} ({box.Width} x {box.Height} px, {new FileInfo(path).Length / 1024} KB)");
    }
}
