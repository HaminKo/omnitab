using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace OmniTab;

/// <summary>
/// OmniTab's icon by the clock, whose menu opens with a left or a right click; grey while
/// paused. Only in the user's copy; the GUI test's copy has the menu without an icon.
/// </summary>
internal sealed class TrayIcon : IDisposable
{
    private readonly Icon _icon = Load("OmniTab.ico");
    private readonly Icon _pausedIcon = Load("OmniTab-paused.ico");
    private readonly NotifyIcon _notifyIcon;

    /// <param name="openMenu">Opens the menu at the mouse.</param>
    public TrayIcon(Action openMenu)
    {
        _notifyIcon = new NotifyIcon { Icon = _icon, Text = "OmniTab", Visible = true };

        // Both buttons (the owner, docs/decisions.md).
        _notifyIcon.MouseClick += (_, e) =>
        {
            if (e.Button is MouseButtons.Left or MouseButtons.Right)
            {
                openMenu();
            }
        };
    }

    public void Dispose()
    {
        // Takes the icon away at once, rather than when the mouse next passes over it.
        _notifyIcon.Dispose();
        _icon.Dispose();
        _pausedIcon.Dispose();
    }

    /// <summary>Grey with "(paused)" in its tooltip while paused; blue otherwise.</summary>
    public void ShowPaused(bool paused)
    {
        _notifyIcon.Icon = paused ? _pausedIcon : _icon;
        _notifyIcon.Text = paused ? "OmniTab (paused)" : "OmniTab";
    }

    // One of OmniTab's icons, drawn by tools/make-icons.ps1 and built into the program
    // (OmniTab.csproj), at the small icon size of the primary monitor's scale, where the tray
    // is (24 px at 150 %); the file has each size the tray can ask for.
    private static Icon Load(string name)
    {
        using Stream stream = typeof(TrayIcon).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"{name} isn't built into OmniTab.");
        return new Icon(stream, SystemInformation.SmallIconSize);
    }
}
