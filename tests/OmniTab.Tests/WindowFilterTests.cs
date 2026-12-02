using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OmniTab.Core;

namespace OmniTab.Tests;

[TestClass]
public sealed class WindowFilterTests
{
    // A normal window on screen; each test changes what it is about.
    private static WindowInfo Window(nint handle, string title = "Window")
    {
        return new WindowInfo { Handle = handle, LastActivePopup = handle, IsVisible = true, Title = title };
    }

    private static List<nint> Tiles(params WindowInfo[] windows)
    {
        WindowFilter filter = new(windows);
        return windows.Where(filter.IsTile).Select(window => window.Handle).ToList();
    }

    [TestMethod]
    public void AVisibleWindowWithATitleIsATile()
    {
        CollectionAssert.AreEqual(new List<nint> { 1 }, Tiles(Window(1)));
    }

    [TestMethod]
    public void HiddenCloakedAndUntitledWindowsAreLeftOut()
    {
        WindowInfo hidden = Window(1) with { IsVisible = false };
        WindowInfo cloaked = Window(2) with { IsCloaked = true };
        WindowInfo untitled = Window(3, title: "");

        CollectionAssert.AreEqual(new List<nint>(), Tiles(hidden, cloaked, untitled));
    }

    [TestMethod]
    public void AToolWindowIsATileOnlyWithAppWindow()
    {
        WindowInfo tool = Window(1) with { IsToolWindow = true };
        WindowInfo toolApp = Window(2) with { IsToolWindow = true, IsAppWindow = true };

        CollectionAssert.AreEqual(new List<nint> { 2 }, Tiles(tool, toolApp));
    }

    [TestMethod]
    public void AGroupShowsItsDialogWhenThatWasActiveLast()
    {
        WindowInfo main = Window(1) with { LastActivePopup = 2 };
        WindowInfo dialog = Window(2) with { Owner = 1 };

        CollectionAssert.AreEqual(new List<nint> { 2 }, Tiles(main, dialog));
    }

    [TestMethod]
    public void AGroupShowsItsMainWindowWhenThatWasActiveLast()
    {
        WindowInfo main = Window(1);
        WindowInfo dialog = Window(2) with { Owner = 1 };

        CollectionAssert.AreEqual(new List<nint> { 1 }, Tiles(main, dialog));
    }

    [TestMethod]
    public void AChainOfOwnedWindowsIsOneTile()
    {
        // Windows reports a dialog of a dialog as the main window's last active pop-up.
        WindowInfo main = Window(1) with { LastActivePopup = 3 };
        WindowInfo window = Window(2) with { Owner = 1, LastActivePopup = 3 };
        WindowInfo dialog = Window(3) with { Owner = 2 };

        CollectionAssert.AreEqual(new List<nint> { 3 }, Tiles(main, window, dialog));
    }

    [TestMethod]
    public void AHiddenOrToolPopupLeavesTheMainWindow()
    {
        WindowInfo main = Window(1) with { LastActivePopup = 2 };
        WindowInfo hiddenPopup = Window(2) with { Owner = 1, IsVisible = false };
        WindowInfo otherMain = Window(3) with { LastActivePopup = 4 };
        WindowInfo toolPopup = Window(4) with { Owner = 3, IsToolWindow = true };

        CollectionAssert.AreEqual(new List<nint> { 1, 3 }, Tiles(main, hiddenPopup, otherMain, toolPopup));
    }

    [TestMethod]
    public void AnUntitledPopupLeavesTheMainWindow()
    {
        WindowInfo main = Window(1) with { LastActivePopup = 2 };
        WindowInfo splash = Window(2, title: "") with { Owner = 1 };

        CollectionAssert.AreEqual(new List<nint> { 1 }, Tiles(main, splash));
    }

    [TestMethod]
    public void APopupOfAnOwnedAppWindowBelongsToThatAppWindow()
    {
        // Windows reports the dialog as the main window's last active pop-up.
        WindowInfo main = Window(1) with { LastActivePopup = 3 };
        WindowInfo appWindow = Window(2) with { Owner = 1, IsAppWindow = true, LastActivePopup = 3 };
        WindowInfo dialog = Window(3) with { Owner = 2 };

        CollectionAssert.AreEqual(new List<nint> { 1, 3 }, Tiles(main, appWindow, dialog));
    }

    [TestMethod]
    public void AWindowWithAHiddenOwnerIsATile()
    {
        WindowInfo hiddenOwner = Window(1, title: "") with { IsVisible = false, LastActivePopup = 2 };
        WindowInfo window = Window(2) with { Owner = 1 };

        CollectionAssert.AreEqual(new List<nint> { 2 }, Tiles(hiddenOwner, window));
    }

    [TestMethod]
    public void AnOwnedAppWindowIsATileNextToItsOwner()
    {
        WindowInfo main = Window(1) with { LastActivePopup = 2 };
        WindowInfo appWindow = Window(2) with { Owner = 1, IsAppWindow = true };

        CollectionAssert.AreEqual(new List<nint> { 1, 2 }, Tiles(main, appWindow));
    }

    [TestMethod]
    public void TheTileOfADialogsMainWindowIsTheDialog()
    {
        WindowInfo main = Window(1) with { LastActivePopup = 2 };
        WindowInfo dialog = Window(2) with { Owner = 1 };
        WindowFilter filter = new([main, dialog]);

        Assert.AreEqual(2, filter.TileOf(1));
        Assert.AreEqual(2, filter.TileOf(2));
    }

    [TestMethod]
    public void AWindowWithoutATileHasTileZero()
    {
        WindowInfo toolWindow = Window(1) with { IsToolWindow = true };
        WindowFilter filter = new([toolWindow]);

        Assert.AreEqual(0, filter.TileOf(1));
        Assert.AreEqual(0, filter.TileOf(0));
        Assert.AreEqual(0, filter.TileOf(99));
    }

    [TestMethod]
    public void AnOwnerThatIsGoneIsIgnored()
    {
        WindowInfo window = Window(2) with { Owner = 99 };

        CollectionAssert.AreEqual(new List<nint> { 2 }, Tiles(window));
    }

    [TestMethod]
    public void ALoopOfOwnersDoesNotHang()
    {
        WindowInfo first = Window(1) with { Owner = 2 };
        WindowInfo second = Window(2) with { Owner = 1 };

        nint group = new WindowFilter([first, second]).GroupOf(1);

        Assert.IsTrue(group is 1 or 2);
    }
}
