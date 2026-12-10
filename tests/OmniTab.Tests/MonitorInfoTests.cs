using Microsoft.VisualStudio.TestTools.UnitTesting;
using OmniTab.Core;

namespace OmniTab.Tests;

[TestClass]
public sealed class MonitorInfoTests
{
    // The owner's left monitor at 150 %, with its taskbar.
    private static readonly MonitorInfo Left = new(11, new PixelRect(-3840, -1440, 3840, 2160), new PixelRect(-3840, -1440, 3840, 2088), 144, false);

    [TestMethod]
    public void TheSameReadingIsTheSameScreen()
    {
        Assert.IsTrue(Left.IsSameScreen(Left with { }));
    }

    [TestMethod]
    public void AnotherWorkAreaIsStillTheSameScreen()
    {
        // Just connected, before its taskbar appeared: the work area is the whole screen.
        MonitorInfo noTaskbar = Left with { WorkArea = Left.Bounds };

        Assert.IsTrue(noTaskbar.IsSameScreen(Left));
        Assert.IsTrue(Left.IsSameScreen(noTaskbar));
    }

    [TestMethod]
    public void AnotherHandleIsAnotherScreen()
    {
        Assert.IsFalse(Left.IsSameScreen(Left with { Handle = 12 }));
    }

    [TestMethod]
    public void AnotherPlaceOrSizeIsAnotherScreen()
    {
        Assert.IsFalse(Left.IsSameScreen(Left with { Bounds = new PixelRect(-3840, -559, 3840, 2160) }));
        Assert.IsFalse(Left.IsSameScreen(Left with { Bounds = new PixelRect(-2560, -1440, 2560, 1440) }));
    }

    [TestMethod]
    public void AnotherScaleIsAnotherScreen()
    {
        Assert.IsFalse(Left.IsSameScreen(Left with { Dpi = 120 }));
    }
}
