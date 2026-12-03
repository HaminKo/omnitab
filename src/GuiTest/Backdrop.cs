using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace GuiTest;

/// <summary>
/// For the screenshots: a light window of the test's over the primary monitor's work area,
/// on top of the user's windows and the test's, below the switcher. What shows through the
/// semi-transparent panel is then always this, never the user's windows; its rows of text
/// show how much shows through. It never takes the front, and as a tool window it gets no
/// tile, in the test copy or in Alt+Tab.
/// </summary>
internal sealed class Backdrop : Form
{
    private const int WS_EX_TOPMOST = 0x8;
    private const int WS_EX_TOOLWINDOW = 0x80;
    private const int WS_EX_NOACTIVATE = 0x08000000;

    private const string Line = "Behind the switcher: the screenshots' backdrop. ";

    public Backdrop(Rectangle area)
    {
        Text = "OmniTab test backdrop";
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.Manual;
        Bounds = area;
        BackColor = Color.FromArgb(0xE8, 0xE8, 0xE8);
    }

    protected override bool ShowWithoutActivation => true;

    // Topmost from the start: WinForms' TopMost property would move it there later with
    // SetWindowPos, which may take the front.
    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams parameters = base.CreateParams;
            parameters.ExStyle |= WS_EX_TOPMOST | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
            return parameters;
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        string row = string.Concat(Enumerable.Repeat(Line, 1 + (ClientSize.Width / 300)));
        Color ink = Color.FromArgb(0x30, 0x30, 0x30);
        using Font font = new("Segoe UI", 14, GraphicsUnit.Pixel);

        // Every other row shifted left, so the text doesn't line up in columns.
        for (int i = 0; 8 + (i * 36) < ClientSize.Height; i++)
        {
            TextRenderer.DrawText(e.Graphics, row, font, new Point(i % 2 == 0 ? 8 : -112, 8 + (i * 36)), ink);
        }
    }
}
