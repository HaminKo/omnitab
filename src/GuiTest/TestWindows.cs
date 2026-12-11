using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using static GuiTest.NativeMethods;

namespace GuiTest;

/// <summary>
/// The test's own windows, the only ones OmniTab's test copy lists: switch targets that are
/// never the user's. Wide (the widest shape a tile takes), so the panel has more than one
/// row; off-screen, so they cover nothing of the user's. Window 3 has a dialog: one group,
/// one tile. On a thread of their own, so they answer Windows while the test waits.
/// A step that closes windows opens more of them (<see cref="OpenMore"/>).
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

    private static readonly Size WindowSize = new(1000, 400);

    private readonly Thread _thread;
    private readonly List<Form> _forms = [];

    // The windows OpenMore opened, with their dialogs.
    private readonly List<TestForm> _more = [];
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

    /// <summary>The handle of window 3's dialog.</summary>
    public nint DialogHandle { get; private set; }

    /// <summary>The title of window number n, counted from 1.</summary>
    public static string TitleOf(int number)
    {
        return $"OmniTab test window {number}";
    }

    /// <summary>The title of the dialog of window number n, opened by <see cref="OpenMore"/>.</summary>
    public static string DialogTitleOf(int number)
    {
        return $"{DialogTitle} of window {number}";
    }

    /// <summary>
    /// Opens test window number n, after the first <see cref="Count"/>, off-screen below them,
    /// for a step that closes it: with an owned dialog (<see cref="DialogTitleOf"/>), or one
    /// that refuses to close, as a program does after "Save changes?" and Cancel.
    /// <see cref="CloseMore"/> closes what's left of them.
    /// </summary>
    /// <returns>The window's handle, and its dialog's or 0.</returns>
    public (nint Window, nint Dialog) OpenMore(int number, bool withDialog, bool refusesClose)
    {
        return _forms[0].Invoke(() =>
        {
            Rectangle screens = SystemInformation.VirtualScreen;
            Point place = new(screens.Right + 100, screens.Top + ((number - 1) * (WindowSize.Height + 20)));
            TestForm window = new(TitleOf(number), Color.Teal, place, WindowSize, number.ToString()) { RefusesClose = refusesClose };
            window.Show();
            _more.Add(window);
            if (!withDialog)
            {
                return (window.Handle, (nint)0);
            }

            TestForm dialog = DialogOf(window, DialogTitleOf(number));
            dialog.Show();
            _more.Add(dialog);

            // Active once, so it's its group's last active pop-up, which has the tile.
            SetActiveWindow(dialog.Handle);
            return (window.Handle, dialog.Handle);
        });
    }

    /// <summary>Closes the windows <see cref="OpenMore"/> opened that are still open, also those that refuse.</summary>
    public void CloseMore()
    {
        _forms[0].Invoke(CloseMoreHere);
    }

    /// <summary>
    /// Keeps the windows' thread busy for this long from now, so they answer nothing
    /// meanwhile, as a busy program's windows; returns once it's busy.
    /// </summary>
    public void KeepBusy(TimeSpan time)
    {
        using ManualResetEventSlim busy = new();
        _forms[0].BeginInvoke(() =>
        {
            busy.Set();
            Thread.Sleep(time);
        });
        busy.Wait();
    }

    /// <summary>
    /// Moves window number n off-screen next to this monitor, so that Windows counts it as on
    /// that monitor, the nearest; <paramref name="before"/> is its place before, for
    /// <see cref="MoveTo"/>. False, and back in its place, when no side of the monitor has room
    /// off-screen with that monitor the nearest; <paramref name="tried"/> then says what each
    /// side gave.
    /// </summary>
    public bool MoveNextTo(int number, Screen screen, out Point before, out string tried)
    {
        List<string> sideResults = [];
        Form form = _forms[number - 1];
        Point place = form.Invoke(() => form.Location);
        Size size = form.Invoke(() => form.Size);
        before = place;

        // In the middle of a side, as next to a corner another monitor can be nearer (one
        // whose edge is a pixel further, measured). Room for twice its size: a window that
        // takes the monitor's scale can grow.
        const int gap = 100;
        Size room = new(2 * size.Width, 2 * size.Height);
        Rectangle bounds = screen.Bounds;
        int left = bounds.Left + ((bounds.Width - room.Width) / 2);
        int top = bounds.Top + ((bounds.Height - room.Height) / 2);
        Point[] sides =
        [
            new(bounds.Right + gap, top),
            new(left, bounds.Bottom + gap),
            new(bounds.Left - gap - room.Width, top),
            new(left, bounds.Top - gap - room.Height),
        ];
        foreach (Point side in sides)
        {
            if (Screen.AllScreens.Any(other => other.Bounds.IntersectsWith(new Rectangle(side, room))))
            {
                sideResults.Add($"{side.X},{side.Y}: on a monitor");
                continue;
            }

            MoveTo(number, side);
            if (!GetWindowRect(_handles[number - 1], out RECT moved))
            {
                sideResults.Add($"{side.X},{side.Y}: its place couldn't be read");
                continue;
            }

            Rectangle now = Rectangle.FromLTRB(moved.Left, moved.Top, moved.Right, moved.Bottom);
            Screen nearest = Screen.FromHandle(_handles[number - 1]);
            if (!Screen.AllScreens.Any(other => other.Bounds.IntersectsWith(now)) && nearest.DeviceName == screen.DeviceName)
            {
                tried = "";
                return true;
            }

            sideResults.Add($"{side.X},{side.Y}: went to {now.Left},{now.Top} to {now.Right},{now.Bottom}, nearest {nearest.DeviceName}");
        }

        MoveTo(number, place);
        tried = $"{screen.DeviceName} {screen.Bounds}; monitors: {string.Join(", ", Screen.AllScreens.Select(other => $"{other.DeviceName} {other.Bounds}"))}; "
            + string.Join("; ", sideResults);
        return false;
    }

    /// <summary>Moves window number n so its top-left corner is here; window 3's dialog moves with it.</summary>
    public void MoveTo(int number, Point place)
    {
        Form form = _forms[number - 1];
        form.Invoke(() =>
        {
            Size shift = new(place.X - form.Left, place.Y - form.Top);
            form.Location = place;
            if (number == WithDialog)
            {
                // The dialog comes after the windows.
                _forms[Count].Location += shift;
            }
        });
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
                    CloseMoreHere();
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

        Size size = WindowSize;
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

        TestForm dialog = DialogOf(_forms[WithDialog - 1], DialogTitle);
        dialog.Show();
        _forms.Add(dialog);
        DialogHandle = dialog.Handle;
    }

    private static TestForm DialogOf(Form owner, string title)
    {
        return new TestForm(title, Color.DimGray, new Point(owner.Left + 300, owner.Top + 50), new Size(400, 300), "dialog")
        {
            FormBorderStyle = FormBorderStyle.FixedDialog,
            ShowInTaskbar = false,
            Owner = owner,
        };
    }

    // On the windows' thread.
    private void CloseMoreHere()
    {
        foreach (TestForm form in _more)
        {
            if (!form.IsDisposed)
            {
                form.RefusesClose = false;
                form.Close();
            }
        }

        _more.Clear();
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

        /// <summary>Cancels every close, as a program does after "Save changes?" and Cancel.</summary>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool RefusesClose { get; set; }

        protected override bool ShowWithoutActivation => true;

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            e.Cancel |= RefusesClose;
            base.OnFormClosing(e);
        }
    }
}
