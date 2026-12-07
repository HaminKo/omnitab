using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OmniTab.Core;

namespace OmniTab.Tests;

[TestClass]
public sealed class MruOrderTests
{
    private static WindowInfo Window(nint handle)
    {
        return new WindowInfo { Handle = handle, LastActivePopup = handle, IsVisible = true, Title = $"Window {handle}" };
    }

    private static List<nint> Arrange(MruOrder mru, params WindowInfo[] windows)
    {
        return mru.Arrange(windows).Select(window => window.Handle).ToList();
    }

    [TestMethod]
    public void UnseenWindowsKeepWindowsOrder()
    {
        CollectionAssert.AreEqual(new List<nint> { 3, 1, 2 }, Arrange(new MruOrder(), Window(3), Window(1), Window(2)));
    }

    [TestMethod]
    public void TheWindowUsedLastComesFirst()
    {
        MruOrder mru = new();
        mru.MoveToFront(2);
        mru.MoveToFront(3);

        CollectionAssert.AreEqual(new List<nint> { 3, 2, 1 }, Arrange(mru, Window(1), Window(2), Window(3)));
    }

    [TestMethod]
    public void SeenWindowsComeBeforeUnseenOnes()
    {
        // A new window that never came to the front goes behind the ones that did.
        MruOrder mru = new();
        mru.MoveToFront(1);
        mru.MoveToFront(2);

        CollectionAssert.AreEqual(new List<nint> { 2, 1, 9 }, Arrange(mru, Window(9), Window(1), Window(2)));
    }

    [TestMethod]
    public void AClosedWindowIsForgotten()
    {
        MruOrder mru = new();
        mru.MoveToFront(1);
        mru.MoveToFront(2);

        CollectionAssert.AreEqual(new List<nint> { 1 }, Arrange(mru, Window(1)));
        CollectionAssert.AreEqual(new List<nint> { 1 }, mru.Handles.ToList());
    }

    [TestMethod]
    public void AReusedHandleStartsUnseen()
    {
        // Window 2 closes; a new window later gets the same handle without coming to the front.
        MruOrder mru = new();
        mru.MoveToFront(1);
        mru.MoveToFront(2);
        Arrange(mru, Window(1));

        CollectionAssert.AreEqual(new List<nint> { 1, 2 }, Arrange(mru, Window(2), Window(1)));
    }

    [TestMethod]
    public void AReopenedWindowComesFirstOnceInFront()
    {
        MruOrder mru = new();
        mru.MoveToFront(1);
        mru.MoveToFront(2);
        mru.MoveToFront(1);

        CollectionAssert.AreEqual(new List<nint> { 1, 2 }, Arrange(mru, Window(2), Window(1)));
    }

    [TestMethod]
    public void AHiddenWindowKeepsItsPlace()
    {
        MruOrder mru = new();
        mru.MoveToFront(1);
        mru.MoveToFront(2);
        Arrange(mru, Window(1), Window(2) with { IsVisible = false });

        CollectionAssert.AreEqual(new List<nint> { 2, 1 }, Arrange(mru, Window(1), Window(2)));
    }

    [TestMethod]
    public void AClosedDialogLeavesItsPlaceToItsMainWindow()
    {
        // Dialog 4 of window 2 was in front; window 2 itself never was. Then the dialog closes.
        MruOrder mru = new();
        mru.MoveToFront(3);
        mru.MoveToFront(4);
        WindowInfo dialog = Window(4) with { Owner = 2 };
        CollectionAssert.AreEqual(new List<nint> { 4, 3, 1 }, Arrange(mru, Window(1), Window(2) with { LastActivePopup = 4 }, dialog, Window(3)));

        CollectionAssert.AreEqual(new List<nint> { 2, 3, 1 }, Arrange(mru, Window(1), Window(2), Window(3)));
        CollectionAssert.AreEqual(new List<nint> { 2, 3 }, mru.Handles.ToList());
    }

    [TestMethod]
    public void AClosedDialogsMainWindowSeenLaterMovesUpToTheDialogsPlace()
    {
        MruOrder mru = new();
        mru.MoveToFront(2);
        mru.MoveToFront(3);
        mru.MoveToFront(4);
        WindowInfo dialog = Window(4) with { Owner = 2 };
        Arrange(mru, Window(1), Window(2) with { LastActivePopup = 4 }, dialog, Window(3));

        CollectionAssert.AreEqual(new List<nint> { 2, 3, 1 }, Arrange(mru, Window(1), Window(2), Window(3)));
        CollectionAssert.AreEqual(new List<nint> { 2, 3 }, mru.Handles.ToList(), "window 2 once");
    }

    [TestMethod]
    public void ADialogInFrontMovesItsGroupsTile()
    {
        // Dialog 4 of window 2 was in front and is closed now (hidden), so the group's tile is window 2.
        MruOrder mru = new();
        mru.MoveToFront(3);
        mru.MoveToFront(4);
        WindowInfo dialog = Window(4) with { Owner = 2, IsVisible = false };

        CollectionAssert.AreEqual(new List<nint> { 2, 3, 1 }, Arrange(mru, Window(1), Window(2), dialog, Window(3)));
    }
}
