using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OmniTab.Core;

namespace OmniTab.Tests;

[TestClass]
public sealed class HotkeysTests
{
    private const int F4 = 0x73;

    private static readonly Hotkey[] Keys = [.. Enum.GetValues<Hotkey>().Where(hotkey => hotkey != Hotkey.None)];

    [TestMethod]
    public void EachHotkeyHasAKeyOfItsOwn()
    {
        int[] codes = [.. Keys.Select(Hotkeys.VirtualKey)];

        Assert.AreEqual(codes.Length, codes.Distinct().Count());
        Assert.IsTrue(codes.All(code => code > 0), string.Join(", ", codes));
        Assert.AreEqual(-1, Hotkeys.VirtualKey(Hotkey.None));
    }

    [TestMethod]
    public void NoHotkeyTypesTheSearchOrIsTheSwitchersOrWindowsOwn()
    {
        foreach (Hotkey hotkey in Keys)
        {
            int code = Hotkeys.VirtualKey(hotkey);
            bool typesOrActs = code is (>= VirtualKeys.A and <= VirtualKeys.Z) or (>= VirtualKeys.Digit0 and <= VirtualKeys.Digit0 + 9)
                or (>= VirtualKeys.NumPad0 and <= VirtualKeys.NumPad0 + 9)
                or VirtualKeys.Space or VirtualKeys.Escape or VirtualKeys.Enter or VirtualKeys.Backspace or VirtualKeys.Delete
                or VirtualKeys.Left or VirtualKeys.Up or VirtualKeys.Right or VirtualKeys.Down or F4;
            Assert.IsFalse(typesOrActs, $"{hotkey} is key {code:X2}");
        }
    }

    [TestMethod]
    [DataRow(Hotkey.Tab, "Alt+Tab")]
    [DataRow(Hotkey.Backtick, "Alt+`")]
    [DataRow(Hotkey.Backslash, "Alt+\\")]
    [DataRow(Hotkey.None, "off")]
    public void DescribesTheKeyWithAlt(Hotkey hotkey, string expected)
    {
        Assert.AreEqual(expected, Hotkeys.Describe(hotkey));
    }

    [TestMethod]
    public void EveryHotkeyIsDescribedByItsCharacter()
    {
        Assert.IsTrue(Keys.All(hotkey => Hotkeys.Describe(hotkey) is { Length: >= 5 } text && text.StartsWith("Alt+", StringComparison.Ordinal)));
        Assert.AreEqual(Keys.Length, Keys.Select(Hotkeys.Describe).Distinct().Count());
    }

    [TestMethod]
    public void TheSettingsWindowOffersEveryKeyOnceThenOff()
    {
        Assert.HasCount(Keys.Length + 1, Hotkeys.Choices);
        CollectionAssert.AreEquivalent(Enum.GetValues<Hotkey>(), Hotkeys.Choices.ToArray());
        Assert.AreEqual(Hotkey.None, Hotkeys.Choices[^1]);
        Assert.AreEqual(Hotkeys.Choices.Count, Hotkeys.Choices.Select(Hotkeys.KeyName).Distinct().Count());
        Assert.AreEqual("Off", Hotkeys.KeyName(Hotkey.None));
        Assert.AreEqual("`", Hotkeys.KeyName(Hotkey.Backtick));
    }
}
