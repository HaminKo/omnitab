using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OmniTab.Core;

namespace OmniTab.Tests;

[TestClass]
public sealed class PanelMonitorsTests
{
    // The owner's three: left at 150 %, the primary laptop at 150 %, right at 100 %.
    private static readonly MonitorInfo Left = new(11, new PixelRect(-3840, -559, 3840, 2160), new PixelRect(-3840, -559, 3840, 2088), 144, false);
    private static readonly MonitorInfo Primary = new(22, new PixelRect(0, 0, 2560, 1600), new PixelRect(0, 0, 2560, 1528), 144, true);
    private static readonly MonitorInfo Right = new(33, new PixelRect(2560, 0, 1920, 1080), new PixelRect(2560, 0, 1920, 1032), 96, false);
    private static readonly IReadOnlyList<MonitorInfo> Three = [Left, Primary, Right];

    private static readonly Settings All = new();
    private static readonly Settings Cursor = new() { Monitors = MonitorMode.Active };
    private static readonly Settings Foreground = new() { Monitors = MonitorMode.Active, ActiveMonitor = ActiveMonitorMode.Foreground };

    [TestMethod]
    public void AllMonitorsGivesEveryMonitorAPanel()
    {
        CollectionAssert.AreEqual(new[] { Left, Primary, Right }, Choose(All, cursor: Right.Handle, front: Left.Handle));
    }

    [TestMethod]
    public void AllMonitorsIgnoresTheWindowFilter()
    {
        Settings filtered = All with { OnlyWindowsOnThisMonitor = true };

        CollectionAssert.AreEqual(new[] { Left, Primary, Right }, Choose(filtered, cursor: Right.Handle, front: 0));
    }

    [TestMethod]
    public void CursorGivesTheMousesMonitor()
    {
        CollectionAssert.AreEqual(new[] { Right }, Choose(Cursor, cursor: Right.Handle, front: Left.Handle));
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(99)]
    public void CursorOnNoKnownMonitorGivesThePrimary(int cursor)
    {
        CollectionAssert.AreEqual(new[] { Primary }, Choose(Cursor, cursor: cursor, front: Left.Handle));
    }

    [TestMethod]
    public void ForegroundGivesTheMonitorOfTheWindowInFront()
    {
        CollectionAssert.AreEqual(new[] { Left }, Choose(Foreground, cursor: Right.Handle, front: Left.Handle));
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(99)]
    public void ForegroundWithoutATileOrAKnownMonitorGivesTheMousesMonitor(int front)
    {
        CollectionAssert.AreEqual(new[] { Right }, Choose(Foreground, cursor: Right.Handle, front: front));
    }

    [TestMethod]
    public void ForegroundWithNeitherKnownGivesThePrimary()
    {
        CollectionAssert.AreEqual(new[] { Primary }, Choose(Foreground, cursor: 0, front: 0));
    }

    [TestMethod]
    public void WithoutAPrimaryTheFirstMonitor()
    {
        CollectionAssert.AreEqual(new[] { Left }, Choose(Cursor, cursor: 0, front: 0, [Left, Right]));
    }

    [TestMethod]
    public void NoMonitorsGiveNoPanels()
    {
        Assert.AreEqual(0, Choose(Cursor, cursor: Right.Handle, front: 0, []).Count);
        Assert.AreEqual(0, Choose(All, cursor: Right.Handle, front: 0, []).Count);
    }

    private static List<MonitorInfo> Choose(Settings settings, nint cursor, nint front, IReadOnlyList<MonitorInfo>? monitors = null)
    {
        return [.. PanelMonitors.Choose(monitors ?? Three, settings, cursor, front)];
    }
}
