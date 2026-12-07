using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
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
    /// "switcher" and "minimized": the primary monitor's panel. "empty": with the window filter,
    /// the panel of the first monitor that isn't the primary, which has none of the test's
    /// windows; skipped with one monitor. "light" and "blurred": the primary monitor's panel in
    /// light colours, and with a blurred background in dark colours.
    /// </summary>
    public static readonly IReadOnlyList<string> Names = ["scale", "switcher", "minimized", "empty", "light", "blurred"];

    // Of backdrop around the panel, in pixels, so its rounded corners show.
    private const int Margin = 16;

    // The test window minimized and selected in "minimized".
    private const int Minimized = 4;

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

            if (name == "minimized")
            {
                nint window = windows.Handles[Minimized - 1];
                ShowWindowAsync(window, SW_SHOWMINNOACTIVE);
                WaitUntil($"test window {Minimized} is minimized", () => IsIconic(window), () => "it isn't");
            }

            app.Send(SwitchCommand.OpenForward);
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
            else
            {
                Program.WaitForTiles(app);
                Program.CheckSelected(app, 0, "tile 1 is selected");
            }

            Thread.Sleep(Drawn);
            Save(app, name, screen);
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
            "empty" => new Settings { OnlyWindowsOnThisMonitor = true },
            "light" => new Settings { Colours = PanelColours.Light },
            "blurred" => new Settings { Background = PanelBackground.Blurred, Colours = PanelColours.Dark },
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

    // The monitor's panel and a margin around it, as the screen shows them. Only over the
    // backdrop: elsewhere the user's windows would show through the panel.
    private static void Save(TestedApp app, string name, Screen screen)
    {
        bool found = GetWindowRect(app.SwitcherOn(screen), out RECT panel);
        Rectangle box = Rectangle.FromLTRB(panel.Left - Margin, panel.Top - Margin, panel.Right + Margin, panel.Bottom + Margin);
        Rectangle backdrop = screen.WorkingArea;
        Check(
            found && backdrop.Contains(box),
            "the panel and its margin are over the backdrop",
            found ? $"panel and margin {box}; backdrop {backdrop}" : "the panel's window is gone");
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
