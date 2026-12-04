using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace GuiTest;

/// <summary>
/// The test's own windows, the only ones OmniTab's test copy lists: switch targets that are
/// never the user's. Wide (the widest shape a tile takes), so the panel has more than one
/// row; off-screen, so they cover nothing of the user's. Window 3 has a dialog: one group,
/// one tile. On a thread of their own, so they answer Windows while the test waits.
/// For the screenshots they're on the primary monitor behind a <see cref="Backdrop"/>:
/// Windows doesn't paint a window that is wholly off-screen, so its thumbnail stays white.
/// A screenshot of another monitor's panel needs a backdrop there too.
/// </summary>
internal sealed class TestWindows : IDisposable
{
    public const int Count = 5;
    public const int WithDialog = 3;
    public const string DialogTitle = "OmniTab test dialog";

    private static readonly Color[] Colors =
    [
        Color.FromArgb(0xC0, 0x39, 0x2B),
        Color.FromArgb(0x27, 0xAE, 0x60),
        Color.FromArgb(0x29, 0x80, 0xB9),
        Color.FromArgb(0x8E, 0x44, 0xAD),
        Color.FromArgb(0xD3, 0x54, 0x00),
    ];

    private readonly Thread _thread;
    private readonly List<Form> _forms = [];
    private readonly List<nint> _handles = [];
    private readonly List<Backdrop> _backdrops = [];

    /// <param name="backdrops">
    /// For the screenshots: the work areas to cover with a backdrop, the primary monitor's
    /// first, where the windows go behind it. None: the windows are off-screen.
    /// </param>
    public TestWindows(IReadOnlyList<Rectangle> backdrops)
    {
        using ManualResetEventSlim ready = new();
        Exception? failed = null;
        _thread = new Thread(() =>
        {
            try
            {
                Open(backdrops);
            }
            catch (Exception e)
            {
                failed = e;
                return;
            }
            finally
            {
                ready.Set();
            }

            Application.Run();
        })
        {
            IsBackground = true,
            Name = "Test windows",
        };
        _thread.SetApartmentState(ApartmentState.STA);
        _thread.Start();
        ready.Wait();
        if (failed != null)
        {
            throw new InvalidOperationException("The test's windows couldn't be opened.", failed);
        }
    }

    /// <summary>The windows' handles; window number n is at n - 1.</summary>
    public IReadOnlyList<nint> Handles => _handles;

    /// <summary>The title of window number n, counted from 1.</summary>
    public static string TitleOf(int number)
    {
        return $"OmniTab test window {number}";
    }

    public void Dispose()
    {
        // Their thread ended early only after an error, which then took the windows with it.
        if (_forms.Count > 0 && _thread.IsAlive)
        {
            try
            {
                _forms[0].Invoke(() =>
                {
                    foreach (Form form in _forms)
                    {
                        form.Close();
                    }

                    // Last, so the windows behind them never show.
                    foreach (Backdrop backdrop in _backdrops)
                    {
                        backdrop.Close();
                    }

                    Application.ExitThread();
                });
            }
            catch (InvalidOperationException)
            {
                // The thread ended meanwhile.
            }
        }

        _thread.Join(TimeSpan.FromSeconds(5));
    }

    private void Open(IReadOnlyList<Rectangle> backdrops)
    {
        Rectangle screens = SystemInformation.VirtualScreen;
        bool behindBackdrop = backdrops.Count > 0;
        Rectangle work = behindBackdrop ? backdrops[0] : Rectangle.Empty;

        // First, so the windows never show over the user's.
        foreach (Rectangle area in backdrops)
        {
            Backdrop backdrop = new(area);
            backdrop.Show();
            _backdrops.Add(backdrop);
        }

        Size size = new(1000, 400);
        for (int number = 1; number <= Count; number++)
        {
            // Off-screen: right of all monitors, one under another. Behind the backdrop:
            // stacked on the primary monitor.
            Point place = behindBackdrop
                ? new(work.Left + (60 * number), work.Top + (80 * number))
                : new(screens.Right + 100, screens.Top + ((number - 1) * (size.Height + 20)));
            TestForm window = new(TitleOf(number), Colors[number - 1], place, size, number.ToString());
            window.Show();
            _forms.Add(window);
            _handles.Add(window.Handle);
        }

        Form owner = _forms[WithDialog - 1];
        TestForm dialog = new(DialogTitle, Color.DimGray, new Point(owner.Left + 300, owner.Top + 50), new Size(400, 300), "dialog")
        {
            FormBorderStyle = FormBorderStyle.FixedDialog,
            ShowInTaskbar = false,
            Owner = owner,
        };
        dialog.Show();
        _forms.Add(dialog);
    }

    // A plain window with a big label, shown without taking the front from the user.
    private sealed class TestForm : Form
    {
        public TestForm(string title, Color color, Point place, Size size, string label)
        {
            Text = title;
            BackColor = color;
            AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.Manual;
            Location = place;
            Size = size;
            Controls.Add(new Label
            {
                Text = label,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                ForeColor = Color.White,
                Font = new Font(FontFamily.GenericSansSerif, 72, FontStyle.Bold),
            });
        }

        protected override bool ShowWithoutActivation => true;
    }
}
