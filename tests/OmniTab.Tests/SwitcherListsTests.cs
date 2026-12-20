using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OmniTab.Core;

namespace OmniTab.Tests;

[TestClass]
public sealed class SwitcherListsTests
{
    // The owner's three: left at 150 %, the primary laptop at 150 %, right at 100 %.
    private static readonly MonitorInfo Left = new(11, new PixelRect(-3840, -559, 3840, 2160), new PixelRect(-3840, -559, 3840, 2088), 144, false);
    private static readonly MonitorInfo Primary = new(22, new PixelRect(0, 0, 2560, 1600), new PixelRect(0, 0, 2560, 1528), 144, true);
    private static readonly MonitorInfo Right = new(33, new PixelRect(2560, 0, 1920, 1080), new PixelRect(2560, 0, 1920, 1032), 96, false);
    private static readonly IReadOnlyList<MonitorInfo> Three = [Left, Primary, Right];

    private static readonly Settings All = new();
    private static readonly Settings Cursor = new() { Monitors = MonitorMode.Active };
    private static readonly Settings Foreground = new() { Monitors = MonitorMode.Active, ActiveMonitor = ActiveMonitorMode.Foreground };

    // In the switcher's order: 1 and 4 on the left monitor, 2 and 5 on the primary, 3 on the right.
    private static readonly IReadOnlyList<WindowInfo> Five =
    [
        Window(1, Left),
        Window(2, Primary),
        Window(3, Right),
        Window(4, Left),
        Window(5, Primary),
    ];

    // For the search, in the switcher's order: 1, in front, 3 and 5 on the primary, 2 on the left, 4 on the right.
    private static readonly IReadOnlyList<WindowInfo> Titled =
    [
        Window(1, Primary) with { Title = "Untitled - Notepad" },
        Window(2, Left) with { Title = "Inbox - Mail" },
        Window(3, Primary) with { Title = "Meeting Notes - Word" },
        Window(4, Right) with { Title = "notes.txt - Notepad" },
        Window(5, Primary) with { Title = "Downloads - File Explorer" },
    ];

    // A window whose title doesn't name its program.
    private static readonly WindowInfo FriendsList =
        Window(3, Left) with { Title = "Friends List", Program = "Steam Client WebHelper", ProgramFile = "steamwebhelper" };

    [TestMethod]
    public void EveryPanelListsEveryWindow()
    {
        SwitcherLists lists = Open(All, cursor: Right);

        CollectionAssert.AreEqual(new[] { Left, Primary, Right }, lists.Panels.Select(panel => panel.Monitor).ToList());
        foreach (PanelList panel in lists.Panels)
        {
            CollectionAssert.AreEqual(Handles(Five), Handles(panel.Windows));
        }
    }

    [TestMethod]
    public void ActiveMonitorModesGiveOnePanelWithEveryWindow()
    {
        SwitcherLists cursor = Open(Cursor, cursor: Right, front: Left);
        SwitcherLists foreground = Open(Foreground, cursor: Right, front: Left);

        Assert.AreEqual(Right, cursor.Panels.Single().Monitor);
        Assert.AreEqual(Left, foreground.Panels.Single().Monitor);
        CollectionAssert.AreEqual(Handles(Five), Handles(cursor.Panels[0].Windows));
        CollectionAssert.AreEqual(Handles(Five), Handles(foreground.Panels[0].Windows));
    }

    [TestMethod]
    [DataRow(true, false, 1)]
    [DataRow(false, false, 0)]
    [DataRow(true, true, 4)]
    [DataRow(false, true, 4)]
    public void StartsLikeASelectionOfTheWholeList(bool frontIsFirst, bool backward, int expected)
    {
        SwitcherLists lists = Open(All, cursor: Primary, frontIsFirst: frontIsFirst, backward: backward);

        Assert.AreEqual(Five[expected], lists.Selected);
        foreach (PanelList panel in lists.Panels)
        {
            Assert.AreEqual(expected, lists.ShownSelection(panel));
        }
    }

    [TestMethod]
    public void EveryPanelShowsTheSameSelectionAfterAMove()
    {
        SwitcherLists lists = Open(All, cursor: Primary);

        lists.MoveForward();
        lists.MoveForward();
        Assert.AreEqual(Five[3], lists.Selected);
        lists.MoveBack();
        lists.MoveTo(4);
        foreach (PanelList panel in lists.Panels)
        {
            Assert.AreEqual(4, lists.ShownSelection(panel));
            Assert.AreEqual(Five[4], panel.Selected);
        }
    }

    [TestMethod]
    public void TheActivePanelIsTheMouses()
    {
        Assert.AreEqual(Right, Open(All, cursor: Right).Active?.Monitor);
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(99)]
    public void WithTheMouseOnNoKnownMonitorThePrimarysPanelIsActive(int cursor)
    {
        SwitcherLists lists = SwitcherLists.Open(Five, Three, All, filtered: false, cursor, 0, frontIsFirst: true, backward: false);

        Assert.AreEqual(Primary, lists.Active?.Monitor);
    }

    [TestMethod]
    public void WithoutAPrimaryTheFirstPanelIsActive()
    {
        SwitcherLists lists = SwitcherLists.Open(Five, [Left, Right], All, filtered: false, 0, 0, frontIsFirst: true, backward: false);

        Assert.AreEqual(Left, lists.Active?.Monitor);
    }

    [TestMethod]
    public void TheActivePanelFollowsTheMouse()
    {
        SwitcherLists lists = Open(All, cursor: Right);

        Assert.IsTrue(lists.Follow(Left.Handle));
        Assert.AreEqual(Left, lists.Active?.Monitor);
        Assert.IsFalse(lists.Follow(Left.Handle), "the same monitor again changes nothing");
        Assert.IsFalse(lists.Follow(0), "an unknown monitor changes nothing");
        Assert.AreEqual(Left, lists.Active?.Monitor);
    }

    [TestMethod]
    public void TheOnlyPanelStaysActiveWhenTheMouseLeavesItsMonitor()
    {
        SwitcherLists lists = Open(Cursor, cursor: Right);

        Assert.IsFalse(lists.Follow(Left.Handle));
        Assert.AreEqual(Right, lists.Active?.Monitor);
        Assert.AreEqual(Five[1], lists.Selected);
    }

    [TestMethod]
    public void NoWindowsSelectNothing()
    {
        SwitcherLists lists = SwitcherLists.Open([], Three, All, filtered: false, Right.Handle, 0, frontIsFirst: false, backward: false);

        Assert.IsNull(lists.Selected);
        Assert.AreEqual(-1, lists.ShownSelection(lists.Panels[0]));
        lists.MoveForward();
        Assert.IsNull(lists.Selected);
    }

    [TestMethod]
    public void NoMonitorsGiveNoPanelsAndSelectNothing()
    {
        SwitcherLists lists = SwitcherLists.Open(Five, [], All, filtered: false, Right.Handle, 0, frontIsFirst: true, backward: false);

        Assert.AreEqual(0, lists.Panels.Count);
        Assert.IsNull(lists.Active);
        Assert.IsNull(lists.Selected);
        lists.MoveForward();
    }

    [TestMethod]
    public void WithTheFilterEachPanelListsItsOwnWindowsInTheSwitchersOrder()
    {
        SwitcherLists lists = OpenFiltered(All, cursor: Right);

        Assert.IsTrue(lists.IsFiltered);
        CollectionAssert.AreEqual(new nint[] { 1, 4 }, Handles(lists.Panels[0].Windows));
        CollectionAssert.AreEqual(new nint[] { 2, 5 }, Handles(lists.Panels[1].Windows));
        CollectionAssert.AreEqual(new nint[] { 3 }, Handles(lists.Panels[2].Windows));
    }

    [TestMethod]
    public void WithTheFilterTheOnlyPanelListsItsMonitorsWindows()
    {
        SwitcherLists cursor = OpenFiltered(Cursor, cursor: Primary, front: Left);
        SwitcherLists foreground = OpenFiltered(Foreground, cursor: Primary, front: Left);

        Assert.AreEqual(Primary, cursor.Panels.Single().Monitor);
        CollectionAssert.AreEqual(new nint[] { 2, 5 }, Handles(cursor.Panels[0].Windows));
        Assert.AreEqual(Left, foreground.Panels.Single().Monitor);
        CollectionAssert.AreEqual(new nint[] { 1, 4 }, Handles(foreground.Panels[0].Windows));
    }

    [TestMethod]
    public void WithTheFilterAWindowOnAMonitorWithoutAPanelIsLeftOut()
    {
        IReadOnlyList<WindowInfo> windows = [Window(1, Left), new WindowInfo { Handle = 6, IsVisible = true, Title = "Gone", Monitor = 99 }];

        SwitcherLists lists = SwitcherLists.Open(windows, Three, All, filtered: true, Left.Handle, 0, frontIsFirst: true, backward: false);

        Assert.AreEqual(1, lists.Panels.Sum(panel => panel.Windows.Count));
    }

    [TestMethod]
    public void WithTheFilterThePanelWithTheWindowInFrontStartsOnItsSecondWindow()
    {
        // Window 1, the window in front, is on the left monitor.
        SwitcherLists lists = OpenFiltered(All, cursor: Left);

        Assert.AreEqual(1, lists.Panels[0].Selection.Index);
        Assert.AreEqual(Five[3], lists.Selected, "a quick Alt+Tab goes to the left monitor's previous window");
    }

    [TestMethod]
    public void WithTheFilterTheOtherPanelsStartOnTheirFirstWindow()
    {
        SwitcherLists lists = OpenFiltered(All, cursor: Primary);

        Assert.AreEqual(0, lists.Panels[1].Selection.Index);
        Assert.AreEqual(0, lists.Panels[2].Selection.Index);
        Assert.AreEqual(Five[1], lists.Selected, "a quick Alt+Tab goes to the primary monitor's most recent window");
    }

    [TestMethod]
    public void WithTheFilterAndNoWindowInFrontEveryPanelStartsOnItsFirstWindow()
    {
        SwitcherLists lists = OpenFiltered(All, cursor: Left, frontIsFirst: false);

        CollectionAssert.AreEqual(new[] { 0, 0, 0 }, lists.Panels.Select(panel => panel.Selection.Index).ToList());
        Assert.AreEqual(Five[0], lists.Selected);
    }

    [TestMethod]
    public void WithTheFilterBackwardStartsEachPanelOnItsLastWindow()
    {
        SwitcherLists lists = OpenFiltered(All, cursor: Left, backward: true);

        CollectionAssert.AreEqual(new[] { 1, 1, 0 }, lists.Panels.Select(panel => panel.Selection.Index).ToList());
    }

    [TestMethod]
    public void WithTheFilterOnlyTheActivePanelShowsItsSelection()
    {
        SwitcherLists lists = OpenFiltered(All, cursor: Primary);

        CollectionAssert.AreEqual(new[] { -1, 0, -1 }, lists.Panels.Select(lists.ShownSelection).ToList());
    }

    [TestMethod]
    public void WithTheFilterTheKeysMoveWithinTheActivePanelsOwnList()
    {
        SwitcherLists lists = OpenFiltered(All, cursor: Primary);

        lists.MoveForward();
        Assert.AreEqual(Five[4], lists.Selected);
        lists.MoveForward();
        Assert.AreEqual(Five[1], lists.Selected, "after its last window comes its first");
        lists.MoveTo(2);
        Assert.AreEqual(Five[1], lists.Selected, "a place outside its list changes nothing");
        Assert.AreEqual(1, lists.Panels[0].Selection.Index, "the other panels keep theirs");
    }

    [TestMethod]
    public void WithTheFilterTheSelectionFollowsTheMouseAndEachPanelKeepsItsOwn()
    {
        SwitcherLists lists = OpenFiltered(All, cursor: Primary);
        Assert.IsTrue(lists.FollowsMouse);
        lists.MoveForward();

        Assert.IsTrue(lists.Follow(Left.Handle));
        Assert.AreEqual(Five[3], lists.Selected);
        CollectionAssert.AreEqual(new[] { 1, -1, -1 }, lists.Panels.Select(lists.ShownSelection).ToList());
        lists.MoveBack();
        Assert.AreEqual(Five[0], lists.Selected);

        Assert.IsTrue(lists.Follow(Primary.Handle));
        Assert.AreEqual(Five[4], lists.Selected, "back on the primary monitor, its selection is where it was");
        Assert.IsTrue(lists.Follow(Left.Handle));
        Assert.AreEqual(Five[0], lists.Selected);
    }

    [TestMethod]
    public void WithTheFilterAMonitorWithoutWindowsSelectsNothing()
    {
        // Nothing on the right monitor.
        IReadOnlyList<WindowInfo> windows = [Window(1, Left), Window(2, Primary)];
        SwitcherLists lists = SwitcherLists.Open(windows, Three, All, filtered: true, Right.Handle, 0, frontIsFirst: true, backward: false);

        Assert.AreEqual(0, lists.Panels[2].Windows.Count);
        Assert.AreEqual(Right, lists.Active?.Monitor);
        Assert.IsNull(lists.Selected, "releasing Alt there does nothing");
        CollectionAssert.AreEqual(new[] { -1, -1, -1 }, lists.Panels.Select(lists.ShownSelection).ToList());
        lists.MoveForward();
        Assert.IsNull(lists.Selected);

        lists.Follow(Primary.Handle);
        Assert.AreEqual(windows[1], lists.Selected);
    }

    [TestMethod]
    public void WithTheFilterTheOnlyPanelKeepsTheSelectionWhenTheMouseLeaves()
    {
        SwitcherLists lists = OpenFiltered(Cursor, cursor: Primary);

        Assert.IsFalse(lists.FollowsMouse);
        Assert.IsFalse(lists.Follow(Left.Handle));
        Assert.AreEqual(Five[1], lists.Selected);
        Assert.AreEqual(0, lists.ShownSelection(lists.Panels[0]));
    }

    [TestMethod]
    public void ShownAgainEveryPanelKeepsTheSelection()
    {
        SwitcherLists before = Open(All, cursor: Primary);
        before.MoveTo(3);

        SwitcherLists again = Open(All, cursor: Primary);
        again.Reselect(before.SelectedWindows());

        CollectionAssert.AreEqual(new[] { Five[3].Handle }, before.SelectedWindows().ToList(), "one selection, shared");
        Assert.AreEqual(Five[3], again.Selected);
        CollectionAssert.AreEqual(new[] { 3, 3, 3 }, again.Panels.Select(again.ShownSelection).ToList());
    }

    [TestMethod]
    public void WithTheFilterShownAgainEachPanelKeepsItsOwnSelection()
    {
        SwitcherLists before = OpenFiltered(All, cursor: Primary);
        before.MoveForward();
        before.Follow(Left.Handle);
        before.MoveForward();
        before.Follow(Primary.Handle);

        SwitcherLists again = OpenFiltered(All, cursor: Primary);
        again.Reselect(before.SelectedWindows());

        Assert.AreEqual(Five[4], again.Selected);
        CollectionAssert.AreEqual(
            new[] { Five[0].Handle, Five[4].Handle, Five[2].Handle },
            again.Panels.Select(panel => panel.Selected?.Handle ?? 0).ToList());
    }

    [TestMethod]
    public void WithTheFilterShownAgainTheActivePanelsChoiceWins()
    {
        // The left monitor is gone, and Windows moved its windows to the primary.
        SwitcherLists before = OpenFiltered(All, cursor: Primary);
        before.MoveForward();
        IReadOnlyList<WindowInfo> moved = Five.Select(window => window.Monitor == Left.Handle ? window with { Monitor = Primary.Handle } : window).ToList();

        SwitcherLists again = SwitcherLists.Open(moved, [Primary, Right], All, filtered: true, Primary.Handle, 0, frontIsFirst: true, backward: false);
        again.Reselect(before.SelectedWindows());

        Assert.AreEqual(Five[4], again.Selected, "not the left panel's window 4, nor the start");
        again.Reselect([99]);
        Assert.AreEqual(Five[4], again.Selected, "a window no panel lists changes nothing");
    }

    [TestMethod]
    public void AfterAClosedWindowTheNextOneTakesItsPlaceAndIsSelected()
    {
        SwitcherLists before = Open(All, cursor: Primary);
        before.MoveTo(2);

        SwitcherLists after = before.WithWindows(Without(Five, 3));

        Assert.AreEqual(Five[3], after.Selected);
        CollectionAssert.AreEqual(new[] { 2, 2, 2 }, after.Panels.Select(after.ShownSelection).ToList());
        CollectionAssert.AreEqual(new[] { Left, Primary, Right }, after.Panels.Select(panel => panel.Monitor).ToList());
        Assert.AreEqual(Primary, after.Active?.Monitor);
    }

    [TestMethod]
    public void AfterTheLastWindowClosedTheNewLastIsSelected()
    {
        SwitcherLists before = Open(All, cursor: Primary);
        before.MoveTo(4);

        Assert.AreEqual(Five[3], before.WithWindows(Without(Five, 5)).Selected);
    }

    [TestMethod]
    public void AfterAnotherWindowClosedTheSelectionKeepsItsWindow()
    {
        SwitcherLists before = Open(All, cursor: Primary);
        before.MoveTo(3);

        SwitcherLists after = before.WithWindows(Without(Five, 1));

        Assert.AreEqual(Five[3], after.Selected);
        Assert.AreEqual(2, after.Active?.Selection.Index);
    }

    [TestMethod]
    public void AfterADialogClosedItsMainWindowTakesItsPlaceAndIsSelected()
    {
        SwitcherLists before = Open(All, cursor: Primary);
        before.MoveTo(1);
        WindowInfo main = Window(20, Primary);

        SwitcherLists after = before.WithWindows([Five[0], main, Five[2], Five[3], Five[4]]);

        Assert.AreEqual(main, after.Selected);
    }

    [TestMethod]
    public void AfterTheOnlyWindowClosedNothingIsSelected()
    {
        SwitcherLists before = SwitcherLists.Open([Five[0]], Three, All, filtered: false, Primary.Handle, 0, frontIsFirst: false, backward: false);

        SwitcherLists after = before.WithWindows([]);

        Assert.IsNull(after.Selected);
        Assert.AreEqual(3, after.Panels.Count);
        Assert.IsTrue(after.Panels.All(panel => after.ShownSelection(panel) == -1));
    }

    [TestMethod]
    public void AfterAClosedWindowThePanelsShareOneSelectionStill()
    {
        SwitcherLists after = Open(All, cursor: Primary).WithWindows(Without(Five, 2));

        after.MoveForward();

        CollectionAssert.AreEqual(new[] { 2, 2, 2 }, after.Panels.Select(after.ShownSelection).ToList());
    }

    [TestMethod]
    public void AfterAClosedWindowTheOnlyPanelStaysOnItsMonitor()
    {
        // Opened with the mouse on the right monitor, which may be elsewhere by now.
        SwitcherLists after = Open(Cursor, cursor: Right).WithWindows(Without(Five, 2));

        Assert.AreEqual(Right, after.Panels.Single().Monitor);
        Assert.AreEqual(Right, after.Active?.Monitor);
    }

    [TestMethod]
    public void WithTheFilterAfterAClosedWindowEachPanelKeepsItsOwnSelection()
    {
        // Left lists 1 and 4 and starts on 4, as 1 is in front; the primary lists 2 and 5, the right 3.
        SwitcherLists before = OpenFiltered(All, cursor: Primary);
        before.MoveForward();
        before.Follow(Left.Handle);

        SwitcherLists after = before.WithWindows(Without(Five, 4));

        Assert.AreEqual(Left, after.Active?.Monitor);
        CollectionAssert.AreEqual(
            new nint[] { 1, 5, 3 },
            after.Panels.Select(panel => panel.Selected?.Handle ?? 0).ToList(),
            "left: 4 closed, 1 is the last; the primary keeps 5; the right keeps 3");
        Assert.AreEqual(Five[0], after.Selected);
        Assert.AreEqual(-1, after.ShownSelection(after.Panels[1]), "only the active panel shows its selection");
    }

    [TestMethod]
    public void WithTheFilterAfterAMonitorsLastWindowClosedItsPanelSelectsNothing()
    {
        SwitcherLists after = OpenFiltered(All, cursor: Right).WithWindows(Without(Five, 3));

        Assert.IsNull(after.Selected);
        Assert.AreEqual(0, after.Panels[2].Windows.Count);
        Assert.AreEqual(Five[1], after.Panels[1].Selected);
    }

    [TestMethod]
    public void WithoutTheFilterTheSelectionDoesntFollowTheMouse()
    {
        Assert.IsFalse(Open(All, cursor: Primary).FollowsMouse);
        Assert.IsFalse(Open(All, cursor: Primary).IsFiltered);
    }

    [TestMethod]
    public void ASearchLeavesTheWindowsWhoseTitleHoldsItCaseIgnored()
    {
        SwitcherLists lists = OpenTitled(All).WithSearch("note");

        Assert.AreEqual("note", lists.Search);
        Assert.IsTrue(lists.IsSearching);
        foreach (PanelList panel in lists.Panels)
        {
            CollectionAssert.AreEqual(new nint[] { 1, 3, 4 }, Handles(panel.Windows), "in the switcher's order");
        }

        CollectionAssert.AreEqual(new nint[] { 1, 3, 4 }, Handles(lists.Matches));
        Assert.AreEqual(5, lists.WindowCount);
    }

    [TestMethod]
    public void ASearchInUpperCaseIsKeptInLowerCase()
    {
        SwitcherLists lists = OpenTitled(All).WithSearch("NoTe");

        Assert.AreEqual("note", lists.Search);
        CollectionAssert.AreEqual(new nint[] { 1, 3, 4 }, Handles(lists.Matches));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void WhenTheWindowInFrontMatchesTheSecondMatchIsSelected(bool backward)
    {
        SwitcherLists lists = OpenTitled(All, backward: backward).WithSearch("note");

        Assert.AreEqual(3, lists.Selected?.Handle, "one step from the window in front, also after Alt+Shift+Tab");
        Assert.IsTrue(lists.Panels.All(panel => lists.ShownSelection(panel) == 1));
    }

    [TestMethod]
    public void WhenTheWindowInFrontDoesntMatchTheFirstMatchIsSelected()
    {
        SwitcherLists lists = OpenTitled(All).WithSearch("notes");

        CollectionAssert.AreEqual(new nint[] { 3, 4 }, Handles(lists.Matches));
        Assert.AreEqual(3, lists.Selected?.Handle);
    }

    [TestMethod]
    public void TheOnlyMatchIsSelectedEvenWhenItsTheWindowInFront()
    {
        SwitcherLists lists = OpenTitled(All).WithSearch("untitled");

        Assert.AreEqual(1, lists.Selected?.Handle);
    }

    [TestMethod]
    public void EachSearchStartsTheSelectionAnew()
    {
        SwitcherLists first = OpenTitled(All).WithSearch("n");
        first.MoveForward();
        first.MoveForward();

        SwitcherLists next = first.WithSearch("no");

        CollectionAssert.AreEqual(new nint[] { 1, 3, 4 }, Handles(next.Matches));
        Assert.AreEqual(3, next.Selected?.Handle);
    }

    [TestMethod]
    public void ASearchWithoutMatchesListsAndSelectsNothing()
    {
        SwitcherLists lists = OpenTitled(All).WithSearch("zzz");

        Assert.AreEqual(3, lists.Panels.Count, "the panels stay, to say so");
        Assert.IsTrue(lists.Panels.All(panel => panel.Windows.Count == 0 && lists.ShownSelection(panel) == -1));
        Assert.IsNull(lists.Selected);
        Assert.AreEqual(0, lists.Matches.Count);
    }

    [TestMethod]
    public void AnEmptySearchListsEveryWindowFromTheStart()
    {
        SwitcherLists searched = OpenTitled(All).WithSearch("note");
        searched.MoveForward();

        SwitcherLists cleared = searched.WithSearch("");

        Assert.IsFalse(cleared.IsSearching);
        CollectionAssert.AreEqual(new nint[] { 1, 2, 3, 4, 5 }, Handles(cleared.Panels[0].Windows));
        Assert.AreEqual(2, cleared.Selected?.Handle, "one step from the window in front");
    }

    [TestMethod]
    public void ASearchKeepsThePanelsAndTheActiveOne()
    {
        SwitcherLists lists = OpenTitled(All, cursor: Right).WithSearch("note");

        CollectionAssert.AreEqual(new[] { Left, Primary, Right }, lists.Panels.Select(panel => panel.Monitor).ToList());
        Assert.AreEqual(Right, lists.Active?.Monitor);
        Assert.IsTrue(lists.Follow(Left.Handle));
        Assert.AreEqual(Left, lists.Active?.Monitor);
    }

    [TestMethod]
    public void WithTheFilterEachPanelSearchesItsOwnWindows()
    {
        SwitcherLists lists = OpenTitled(All, filtered: true).WithSearch("note");

        Assert.AreEqual(0, lists.Panels[0].Windows.Count, "the left monitor has only the mail");
        CollectionAssert.AreEqual(new nint[] { 1, 3 }, Handles(lists.Panels[1].Windows));
        CollectionAssert.AreEqual(new nint[] { 4 }, Handles(lists.Panels[2].Windows));
        Assert.AreEqual(3, lists.Panels[1].Selected?.Handle, "the window in front is its first");
        Assert.AreEqual(4, lists.Panels[2].Selected?.Handle);
        Assert.AreEqual(3, lists.Selected?.Handle, "the primary's panel is active");
    }

    [TestMethod]
    public void AfterAClosedWindowTheSearchStays()
    {
        SwitcherLists searched = OpenTitled(All).WithSearch("note");

        SwitcherLists after = searched.WithWindows(Without(Titled, 3));

        Assert.AreEqual("note", after.Search);
        CollectionAssert.AreEqual(new nint[] { 1, 4 }, Handles(after.Panels[0].Windows));
        Assert.AreEqual(4, after.Selected?.Handle, "the next match takes the closed one's place");
        Assert.AreEqual(4, after.WindowCount);
    }

    [TestMethod]
    public void AfterAClosedWindowTheClearedSearchStartsFromTheWindowsLeft()
    {
        SwitcherLists after = OpenTitled(All).WithSearch("note").WithWindows(Without(Titled, 2));

        CollectionAssert.AreEqual(new nint[] { 1, 3, 4, 5 }, Handles(after.WithSearch("").Matches));
    }

    [TestMethod]
    public void TypingIsRememberedUntilTheSwitchEnds()
    {
        SwitcherLists opened = OpenTitled(All);
        SwitcherLists cleared = opened.WithSearch("n").WithSearch("");

        Assert.IsFalse(opened.HasTyped, "nothing typed at Alt+Tab");
        Assert.IsTrue(cleared.HasTyped, "Backspace emptied the text, but a key was typed");
        Assert.IsFalse(cleared.IsSearching);
        Assert.IsTrue(cleared.WithWindows(Without(Titled, 2)).HasTyped, "kept after a closed window");
        Assert.IsFalse(opened.WithWindows(Without(Titled, 2)).HasTyped);
    }

    [TestMethod]
    [DataRow("friends", DisplayName = "the title")]
    [DataRow("steam", DisplayName = "the program's name and file name")]
    [DataRow("client", DisplayName = "the program's name only")]
    [DataRow("steamwebhelper", DisplayName = "the program's file name only")]
    [DataRow("FrIeNdS", DisplayName = "case ignored")]
    public void AWindowMatchesByItsTitleOrItsProgram(string search)
    {
        Assert.IsTrue(SwitcherLists.IsMatch(FriendsList, search));
    }

    [TestMethod]
    public void AWindowWithoutTheTextInItsTitleOrProgramDoesntMatch()
    {
        Assert.IsFalse(SwitcherLists.IsMatch(FriendsList, "chrome"));
        Assert.IsFalse(SwitcherLists.IsMatch(new WindowInfo { Handle = 7, Title = "Calculator" }, "steam"), "a window whose program is unknown, by its title only");
    }

    [TestMethod]
    public void ASearchLeavesTheWindowsOfTheProgramWhateverTheirTitles()
    {
        IReadOnlyList<WindowInfo> windows =
        [
            Window(1, Primary) with { Title = "Steam", Program = "Steam Client WebHelper", ProgramFile = "steamwebhelper" },
            Window(2, Primary) with { Title = "Inbox", Program = "Google Chrome", ProgramFile = "chrome" },
            FriendsList with { Monitor = Primary.Handle },
            Window(4, Primary) with { Title = "0 + 2 = 2", Program = "Calculator" },
        ];

        SwitcherLists lists = SwitcherLists.Open(windows, Three, All, filtered: false, Primary.Handle, Primary.Handle, frontIsFirst: true, backward: false);

        CollectionAssert.AreEqual(new nint[] { 1, 3 }, Handles(lists.WithSearch("steam").Matches));
        CollectionAssert.AreEqual(new nint[] { 2 }, Handles(lists.WithSearch("google").Matches), "by the description");
        CollectionAssert.AreEqual(new nint[] { 2 }, Handles(lists.WithSearch("chrome").Matches), "by the file name");
        CollectionAssert.AreEqual(new nint[] { 4 }, Handles(lists.WithSearch("calc").Matches), "a Store app by its own name");
    }

    private static WindowInfo Window(int handle, MonitorInfo monitor)
    {
        return new WindowInfo { Handle = handle, IsVisible = true, Title = $"Window {handle} on {monitor.Handle}", Monitor = monitor.Handle };
    }

    private static List<WindowInfo> Without(IEnumerable<WindowInfo> windows, int handle)
    {
        return windows.Where(window => window.Handle != handle).ToList();
    }

    private static List<nint> Handles(IEnumerable<WindowInfo> windows)
    {
        return windows.Select(window => window.Handle).ToList();
    }

    private static SwitcherLists Open(
        Settings settings, MonitorInfo cursor, MonitorInfo? front = null, bool frontIsFirst = true, bool backward = false)
    {
        return SwitcherLists.Open(Five, Three, settings, filtered: false, cursor.Handle, front?.Handle ?? 0, frontIsFirst, backward);
    }

    // As the own-windows hotkey opens it: each panel lists only its monitor's windows.
    private static SwitcherLists OpenFiltered(
        Settings settings, MonitorInfo cursor, MonitorInfo? front = null, bool frontIsFirst = true, bool backward = false)
    {
        return SwitcherLists.Open(Five, Three, settings, filtered: true, cursor.Handle, front?.Handle ?? 0, frontIsFirst, backward);
    }

    // Window 1, in front, is first.
    private static SwitcherLists OpenTitled(Settings settings, MonitorInfo? cursor = null, bool backward = false, bool filtered = false)
    {
        return SwitcherLists.Open(Titled, Three, settings, filtered, (cursor ?? Primary).Handle, Primary.Handle, frontIsFirst: true, backward);
    }
}
