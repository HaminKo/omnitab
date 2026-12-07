using Microsoft.VisualStudio.TestTools.UnitTesting;
using OmniTab.Core;

namespace OmniTab.Tests;

[TestClass]
public sealed class SettingsTests
{
    [TestMethod]
    public void TheDefaultsAreAllMonitorsAllWindowsTheMouseSeeThroughAndWindowsColours()
    {
        Settings defaults = new();

        Assert.AreEqual(MonitorMode.All, defaults.Monitors);
        Assert.AreEqual(ActiveMonitorMode.Cursor, defaults.ActiveMonitor);
        Assert.IsFalse(defaults.OnlyWindowsOnThisMonitor);
        Assert.AreEqual(PanelBackground.SeeThrough, defaults.Background);
        Assert.AreEqual(PanelColours.FollowWindows, defaults.Colours);
    }

    [TestMethod]
    public void ReadsEverySetting()
    {
        Settings settings = Settings.Parse(
            """{ "monitors": "active", "activeMonitor": "foreground", "onlyWindowsOnThisMonitor": true, "background": "blurred", "colours": "light" }""",
            out string? problem);

        Assert.IsNull(problem);
        Assert.AreEqual(
            new Settings
            {
                Monitors = MonitorMode.Active,
                ActiveMonitor = ActiveMonitorMode.Foreground,
                OnlyWindowsOnThisMonitor = true,
                Background = PanelBackground.Blurred,
                Colours = PanelColours.Light,
            },
            settings);
    }

    [TestMethod]
    [DataRow("{}")]
    [DataRow("""{ "monitors": "all" }""")]
    [DataRow("""{ "activeMonitor": "cursor", "onlyWindowsOnThisMonitor": false }""")]
    [DataRow("""{ "background": "seeThrough", "colours": "followWindows" }""")]
    public void AKeyLeftOutKeepsItsDefault(string json)
    {
        Assert.AreEqual(new Settings(), Settings.Parse(json, out string? problem));
        Assert.IsNull(problem);
    }

    [TestMethod]
    [DataRow("""{ "Monitors": "Active" }""")]
    [DataRow("""{ "MONITORS": "ACTIVE" }""")]
    [DataRow("""
        {
          // Comments and a trailing comma are fine.
          "monitors": "active",
        }
        """)]
    public void ForgivesCaseCommentsAndATrailingComma(string json)
    {
        Assert.AreEqual(new Settings { Monitors = MonitorMode.Active }, Settings.Parse(json, out string? problem));
        Assert.IsNull(problem);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("   ")]
    [DataRow("null")]
    [DataRow("[]")]
    [DataRow("""{ "monitors": "active" """)]
    [DataRow("""{ "monitors": "left" }""")]
    [DataRow("""{ "monitors": 1 }""")]
    [DataRow("""{ "monitors": "1" }""")]
    [DataRow("""{ "monitors": null }""")]
    [DataRow("""{ "monitor": "active" }""")]
    [DataRow("""{ "monitors": "active", "onlyWindowsOnThisMonitor": "yes" }""")]
    [DataRow("""{ "background": "blurry" }""")]
    [DataRow("""{ "background": "see-through" }""")]
    [DataRow("""{ "colors": "light" }""")]
    public void ABrokenFileGivesTheDefaultsAndSaysWhy(string json)
    {
        Settings settings = Settings.Parse(json, out string? problem);

        Assert.AreEqual(new Settings(), settings);
        Assert.IsFalse(string.IsNullOrWhiteSpace(problem));
    }

    [TestMethod]
    [DataRow(MonitorMode.All, ActiveMonitorMode.Cursor, false)]
    [DataRow(MonitorMode.All, ActiveMonitorMode.Cursor, true)]
    [DataRow(MonitorMode.All, ActiveMonitorMode.Foreground, false)]
    [DataRow(MonitorMode.All, ActiveMonitorMode.Foreground, true)]
    [DataRow(MonitorMode.Active, ActiveMonitorMode.Cursor, false)]
    [DataRow(MonitorMode.Active, ActiveMonitorMode.Cursor, true)]
    [DataRow(MonitorMode.Active, ActiveMonitorMode.Foreground, false)]
    [DataRow(MonitorMode.Active, ActiveMonitorMode.Foreground, true)]
    public void WrittenSettingsReadBackTheSame(MonitorMode monitors, ActiveMonitorMode activeMonitor, bool onlyWindowsOnThisMonitor)
    {
        Settings settings = new() { Monitors = monitors, ActiveMonitor = activeMonitor, OnlyWindowsOnThisMonitor = onlyWindowsOnThisMonitor };

        Assert.AreEqual(settings, Settings.Parse(settings.ToJson(), out string? problem));
        Assert.IsNull(problem);
    }

    [TestMethod]
    [DataRow(PanelBackground.SeeThrough, PanelColours.FollowWindows)]
    [DataRow(PanelBackground.Blurred, PanelColours.Dark)]
    [DataRow(PanelBackground.Solid, PanelColours.Light)]
    public void TheLookReadsBackTheSame(PanelBackground background, PanelColours colours)
    {
        Settings settings = new() { OnlyWindowsOnThisMonitor = true, Background = background, Colours = colours };

        Assert.AreEqual(settings, Settings.Parse(settings.ToJson(), out string? problem));
        Assert.IsNull(problem);
    }

    [TestMethod]
    public void WritesEveryKeyAsTheGuideNamesIt()
    {
        string json = new Settings { Monitors = MonitorMode.Active, ActiveMonitor = ActiveMonitorMode.Foreground }.ToJson();

        Assert.Contains("\"monitors\": \"active\"", json);
        Assert.Contains("\"activeMonitor\": \"foreground\"", json);
        Assert.Contains("\"onlyWindowsOnThisMonitor\": false", json);
        Assert.Contains("\"background\": \"seeThrough\"", json);
        Assert.Contains("\"colours\": \"followWindows\"", json);
    }

    [TestMethod]
    public void AMisspeltKeyIsNamed()
    {
        Settings.Parse("""{ "activeMonitors": "foreground" }""", out string? problem);

        Assert.IsNotNull(problem);
        Assert.Contains("activeMonitors", problem);
    }
}
