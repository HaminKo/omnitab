using Microsoft.VisualStudio.TestTools.UnitTesting;
using OmniTab.Core;

namespace OmniTab.Tests;

[TestClass]
public sealed class SelectionTests
{
    [TestMethod]
    [DataRow(0, -1)]
    [DataRow(1, 0)]
    [DataRow(2, 1)]
    [DataRow(5, 1)]
    public void StartsOnTheSecondWindow(int count, int expected)
    {
        Assert.AreEqual(expected, new Selection(count).Index);
    }

    [TestMethod]
    [DataRow(0, -1)]
    [DataRow(1, 0)]
    [DataRow(2, 0)]
    [DataRow(5, 0)]
    public void StartsOnTheFirstWindowWhenTheWindowInFrontHasNoTile(int count, int expected)
    {
        Assert.AreEqual(expected, new Selection(count, frontIsFirst: false).Index);
    }

    [TestMethod]
    [DataRow(0, true, -1)]
    [DataRow(1, true, 0)]
    [DataRow(5, true, 4)]
    [DataRow(1, false, 0)]
    [DataRow(5, false, 4)]
    public void BackwardStartsOnTheLastWindow(int count, bool frontIsFirst, int expected)
    {
        Assert.AreEqual(expected, new Selection(count, frontIsFirst, backward: true).Index);
    }

    [TestMethod]
    public void ForwardGoesThroughAllWindowsAndWraps()
    {
        Selection selection = new(3);

        selection.MoveForward();
        Assert.AreEqual(2, selection.Index);
        selection.MoveForward();
        Assert.AreEqual(0, selection.Index);
        selection.MoveForward();
        Assert.AreEqual(1, selection.Index);
    }

    [TestMethod]
    public void BackGoesThroughAllWindowsAndWraps()
    {
        Selection selection = new(3);

        selection.MoveBack();
        Assert.AreEqual(0, selection.Index);
        selection.MoveBack();
        Assert.AreEqual(2, selection.Index);
        selection.MoveBack();
        Assert.AreEqual(1, selection.Index);
    }

    [TestMethod]
    public void OneWindowStaysSelected()
    {
        Selection selection = new(1);

        selection.MoveForward();
        Assert.AreEqual(0, selection.Index);
        selection.MoveBack();
        Assert.AreEqual(0, selection.Index);
    }

    [TestMethod]
    public void AnEmptyListHasNoSelection()
    {
        Selection selection = new(0);

        selection.MoveForward();
        Assert.AreEqual(-1, selection.Index);
        selection.MoveBack();
        Assert.AreEqual(-1, selection.Index);
        selection.MoveTo(0);
        Assert.AreEqual(-1, selection.Index);
    }

    [TestMethod]
    public void MoveToSelectsAPlaceInTheListAndIgnoresOthers()
    {
        Selection selection = new(5);

        selection.MoveTo(3);
        Assert.AreEqual(3, selection.Index);
        selection.MoveTo(5);
        Assert.AreEqual(3, selection.Index);
        selection.MoveTo(-1);
        Assert.AreEqual(3, selection.Index);
        selection.MoveTo(0);
        Assert.AreEqual(0, selection.Index);
    }
}
