using System;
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
    /// WM_APP + 1, posted to that window with a <see cref="SwitchCommand"/> as wParam: runs
    /// the command as if the keyboard hook had sent it.
    /// </summary>
    public const int CommandMessage = 0x8001;

    /// <summary>
    /// WM_APP + 2, posted to that window with a tile's place in the list as wParam: a click on
    /// that tile. Posted mouse messages reach WPF only now and then, depending on where the
    /// real mouse is (docs/research/gui-testing.md).
    /// </summary>
    public const int ClickMessage = 0x8002;

    /// <summary>The ItemStatus of the selected tile's title; the others have none.</summary>
    public const string SelectedStatus = "selected";

    /// <summary>The automation id of the title of the tile at this place in the list.</summary>
    public static string TileId(int index)
    {
        return $"Tile{index + 1}";
    }
}

/// <summary>
/// The test copy's hidden message-only window: the GUI test posts the switcher's commands
/// and clicks to it instead of pressing keys and clicking, which would reach the window in
/// front and move the user's mouse.
/// </summary>
internal sealed class GuiTestWindow : IDisposable
{
    private readonly Action<SwitchCommand> _onCommand;
    private readonly Action<int> _onClick;
    private readonly HwndSource _source;

    /// <param name="onCommand">Runs a posted command.</param>
    /// <param name="onClick">Clicks the tile at this place in the list.</param>
    public GuiTestWindow(Action<SwitchCommand> onCommand, Action<int> onClick)
    {
        _onCommand = onCommand;
        _onClick = onClick;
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
            _onCommand((SwitchCommand)(int)wParam);
        }
        else if (msg == GuiTestContract.ClickMessage)
        {
            handled = true;
            _onClick((int)wParam);
        }

        return 0;
    }
}
