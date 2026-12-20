using Microsoft.VisualStudio.TestTools.UnitTesting;
using OmniTab.Core;

namespace OmniTab.Tests;

[TestClass]
public sealed class SettingsTests
{
    [TestMethod]
    public void TheDefaultsAreAllMonitorsAltTabAndAltBacktickTheMouseSeeThroughAndWindowsColours()
    {
        Settings defaults = new();

        Assert.AreEqual(MonitorMode.All, defaults.Monitors);
        Assert.AreEqual(ActiveMonitorMode.Cursor, defaults.ActiveMonitor);
        Assert.AreEqual(Hotkey.Tab, defaults.AllWindowsKey);
        Assert.AreEqual(Hotkey.Backtick, defaults.OwnWindowsKey);
        Assert.AreEqual(PanelBackground.SeeThrough, defaults.Background);
        Assert.AreEqual(PanelColours.FollowWindows, defaults.Colours);
    }

    [TestMethod]
    public void ReadsEverySetting()
    {
        Settings settings = Settings.Parse(
            """{ "monitors": "active", "activeMonitor": "foreground", "allWindowsKey": "slash", "ownWindowsKey": "none", "background": "blurred", "colours": "light" }""",
            out string? problem);

        Assert.IsNull(problem);
        Assert.AreEqual(
            new Settings
            {
                Monitors = MonitorMode.Active,
                ActiveMonitor = ActiveMonitorMode.Foreground,
                AllWindowsKey = Hotkey.Slash,
                OwnWindowsKey = Hotkey.None,
                Background = PanelBackground.Blurred,
                Colours = PanelColours.Light,
            },
            settings);
    }

    [TestMethod]
    [DataRow("{}")]
    [DataRow("""{ "monitors": "all" }""")]
    [DataRow("""{ "activeMonitor": "cursor", "allWindowsKey": "tab" }""")]
    [DataRow("""{ "ownWindowsKey": "backtick" }""")]
    [DataRow("""{ "onlyWindowsOnThisMonitor": false }""")]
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
    [DataRow("""{ "allWindowsKey": "f4" }""")]
    [DataRow("""{ "ownWindowsKey": "a" }""")]
    [DataRow("""{ "ownWindowsKey": "`" }""")]
    [DataRow("""{ "allWindowsKey": "backtick" }""")]
    [DataRow("""{ "allWindowsKey": "minus", "ownWindowsKey": "minus" }""")]
    [DataRow("""{ "onlyWindowsOnThisMonitor": true, "allWindowsKey": "tab", "ownWindowsKey": "tab" }""")]
    public void ABrokenFileGivesTheDefaultsAndSaysWhy(string json)
    {
        Settings settings = Settings.Parse(json, out string? problem);

        Assert.AreEqual(new Settings(), settings);
        Assert.IsFalse(string.IsNullOrWhiteSpace(problem));
    }

    [TestMethod]
    [DataRow(MonitorMode.All, ActiveMonitorMode.Cursor, Hotkey.Tab, Hotkey.Backtick)]
    [DataRow(MonitorMode.All, ActiveMonitorMode.Foreground, Hotkey.Backtick, Hotkey.Tab)]
    [DataRow(MonitorMode.Active, ActiveMonitorMode.Cursor, Hotkey.None, Hotkey.None)]
    [DataRow(MonitorMode.Active, ActiveMonitorMode.Foreground, Hotkey.Backslash, Hotkey.Quote)]
    public void WrittenSettingsReadBackTheSame(MonitorMode monitors, ActiveMonitorMode activeMonitor, Hotkey allWindowsKey, Hotkey ownWindowsKey)
    {
        Settings settings = new() { Monitors = monitors, ActiveMonitor = activeMonitor, AllWindowsKey = allWindowsKey, OwnWindowsKey = ownWindowsKey };

        Assert.AreEqual(settings, Settings.Parse(settings.ToJson(), out string? problem));
        Assert.IsNull(problem);
    }

    [TestMethod]
    [DataRow(PanelBackground.SeeThrough, PanelColours.FollowWindows)]
    [DataRow(PanelBackground.Blurred, PanelColours.Dark)]
    [DataRow(PanelBackground.Solid, PanelColours.Light)]
    public void TheLookReadsBackTheSame(PanelBackground background, PanelColours colours)
    {
        Settings settings = new() { Background = background, Colours = colours };

        Assert.AreEqual(settings, Settings.Parse(settings.ToJson(), out string? problem));
        Assert.IsNull(problem);
    }

    [TestMethod]
    public void WritesEveryKeyAsTheGuideNamesIt()
    {
        string json = new Settings { Monitors = MonitorMode.Active, ActiveMonitor = ActiveMonitorMode.Foreground }.ToJson();

        Assert.Contains("\"monitors\": \"active\"", json);
        Assert.Contains("\"activeMonitor\": \"foreground\"", json);
        Assert.Contains("\"allWindowsKey\": \"tab\"", json);
        Assert.Contains("\"ownWindowsKey\": \"backtick\"", json);
        Assert.DoesNotContain("onlyWindowsOnThisMonitor", json);
        Assert.Contains("\"background\": \"seeThrough\"", json);
        Assert.Contains("\"colours\": \"followWindows\"", json);
    }

    [TestMethod]
    public void AnOlderFileWithTheWindowFilterOnSwapsTheHotkeys()
    {
        Settings settings = Settings.Parse("""{ "monitors": "all", "onlyWindowsOnThisMonitor": true, "colours": "dark" }""", out string? problem);

        // So Alt+Tab goes on listing each monitor's own windows; saved, the old key is gone.
        Assert.IsNull(problem);
        Assert.AreEqual(new Settings { AllWindowsKey = Hotkey.Backtick, OwnWindowsKey = Hotkey.Tab, Colours = PanelColours.Dark }, settings);
        Assert.DoesNotContain("onlyWindowsOnThisMonitor", settings.ToJson());
    }

    [TestMethod]
    public void TheOldWindowFilterKeepsHotkeysSetByHand()
    {
        Settings settings = Settings.Parse(
            """{ "onlyWindowsOnThisMonitor": true, "allWindowsKey": "minus", "ownWindowsKey": "tab" }""",
            out string? problem);

        Assert.IsNull(problem);
        Assert.AreEqual(new Settings { AllWindowsKey = Hotkey.Minus, OwnWindowsKey = Hotkey.Tab }, settings);
    }

    [TestMethod]
    public void TheSameHotkeyTwiceIsNamed()
    {
        Settings.Parse("""{ "allWindowsKey": "comma", "ownWindowsKey": "comma" }""", out string? problem);

        Assert.IsNotNull(problem);
        Assert.Contains("Alt+,", problem);
    }

    [TestMethod]
    public void AMisspeltKeyIsNamed()
    {
        Settings.Parse("""{ "activeMonitors": "foreground" }""", out string? problem);

        Assert.IsNotNull(problem);
        Assert.Contains("activeMonitors", problem);
    }
}
