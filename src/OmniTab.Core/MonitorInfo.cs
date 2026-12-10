namespace OmniTab.Core;

/// <summary>One monitor as Windows reports it, in physical pixels.</summary>
/// <param name="Handle">The monitor's handle (HMONITOR).</param>
/// <param name="Bounds">The whole monitor.</param>
/// <param name="WorkArea">The monitor without the taskbar.</param>
/// <param name="Dpi">Its scale as a DPI: 96 at 100 %, 144 at 150 %.</param>
/// <param name="IsPrimary">The primary monitor, whose top-left corner is (0, 0).</param>
public sealed record MonitorInfo(nint Handle, PixelRect Bounds, PixelRect WorkArea, int Dpi, bool IsPrimary)
{
    /// <summary>The scale: 1.0 at 100 %, 1.5 at 150 %.</summary>
    public double Scale => Dpi / 96.0;

    /// <summary>
    /// The same screen as this one, read again: the same handle, place and scale; its work
    /// area (the taskbar) may differ. Its panel is kept through a display change.
    /// </summary>
    public bool IsSameScreen(MonitorInfo other)
    {
        return Handle == other.Handle && Bounds == other.Bounds && Dpi == other.Dpi;
    }
}
