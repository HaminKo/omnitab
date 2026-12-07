using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using static OmniTab.NativeMethods;

namespace OmniTab;

/// <summary>
/// OmniTab's icon by the clock, whose menu opens with a left or a right click; grey while
/// paused. Only in the user's copy; the GUI test's copy has the menu without an icon.
/// </summary>
internal sealed class TrayIcon : IDisposable
{
    // Windows blue, as Windows 11's own accent colour by default.
    private static readonly Color Blue = Color.FromArgb(0, 103, 192);

    // Mid grey: seen on a dark taskbar and a light one.
    private static readonly Color Grey = Color.FromArgb(128, 128, 128);

    private readonly nint _iconHandle;
    private readonly nint _pausedIconHandle;
    private readonly Icon _icon;
    private readonly Icon _pausedIcon;
    private readonly NotifyIcon _notifyIcon;

    /// <param name="openMenu">Opens the menu at the mouse.</param>
    public TrayIcon(Action openMenu)
    {
        _iconHandle = Draw(Blue);
        _pausedIconHandle = Draw(Grey);
        _icon = Icon.FromHandle(_iconHandle);
        _pausedIcon = Icon.FromHandle(_pausedIconHandle);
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
        DestroyIcon(_iconHandle);
        DestroyIcon(_pausedIconHandle);
    }

    /// <summary>Grey with "(paused)" in its tooltip while paused; blue otherwise.</summary>
    public void ShowPaused(bool paused)
    {
        _notifyIcon.Icon = paused ? _pausedIcon : _icon;
        _notifyIcon.Text = paused ? "OmniTab (paused)" : "OmniTab";
    }

    // Three white tiles on a rounded square: a switcher. Drawn here until To do 7 brings
    // OmniTab's own icon. At the small icon size of the primary monitor's scale, where the
    // tray is (24 px at 150 %); laid out on a grid of 16, one step a pixel at 100 %.
    private static nint Draw(Color background)
    {
        Size size = SystemInformation.SmallIconSize;
        float step = size.Width / 16f;
        using Bitmap bitmap = new(size.Width, size.Height);
        using (Graphics graphics = Graphics.FromImage(bitmap))
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using SolidBrush square = new(background);
            graphics.FillRoundedRectangle(square, new RectangleF(0, 2 * step, 16 * step, 12 * step), new SizeF(4 * step, 4 * step));

            // Tiles on whole pixels, so their edges stay sharp.
            graphics.SmoothingMode = SmoothingMode.None;
            using SolidBrush tile = new(Color.White);
            for (int i = 0; i < 3; i++)
            {
                int left = (int)MathF.Round((2 + (i * 4.25f)) * step);
                int right = (int)MathF.Round((5.5f + (i * 4.25f)) * step);
                graphics.FillRectangle(tile, left, (int)MathF.Round(5 * step), right - left, (int)MathF.Round(6 * step));
            }
        }

        return bitmap.GetHicon();
    }
}
