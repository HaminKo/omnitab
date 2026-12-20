using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OmniTab.Core;

namespace OmniTab.Tests;

/// <summary>The settings file, in a temporary folder of each test's own.</summary>
[TestClass]
public sealed class SettingsFileTests
{
    private const string Broken = """{ "monitors": "left" }""";

    private static readonly Settings ActiveOnly = new() { Monitors = MonitorMode.Active, AllWindowsKey = Hotkey.Backtick, OwnWindowsKey = Hotkey.Tab };

    private string _folder = "";
    private SettingsFile _file = new("");

    [TestInitialize]
    public void MakeFolder()
    {
        _folder = Path.Combine(Path.GetTempPath(), "omnitab-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_folder);
        _file = new SettingsFile(Path.Combine(_folder, "settings.json"));
    }

    [TestCleanup]
    public void DeleteFolder()
    {
        Directory.Delete(_folder, recursive: true);
    }

    [TestMethod]
    public void SavedSettingsReadBackTheSame()
    {
        Assert.IsTrue(_file.Save(ActiveOnly, out _));

        Assert.AreEqual(ActiveOnly, _file.Read(out string report));
        Assert.Contains("Settings file", report);
        CollectionAssert.AreEquivalent(new[] { "settings.json" }, FileNames());
    }

    [TestMethod]
    public void AMissingFileGivesTheDefaults()
    {
        Assert.AreEqual(new Settings(), _file.Read(out string report));
        Assert.Contains("No settings file", report);
    }

    [TestMethod]
    public void AMissingFolderIsMadeAtTheFirstSave()
    {
        SettingsFile file = new(Path.Combine(_folder, "OmniTab", "settings.json"));

        Assert.IsTrue(file.Save(ActiveOnly, out _));

        Assert.AreEqual(ActiveOnly, file.Read(out _));
    }

    [TestMethod]
    public void ABrokenFileGivesTheDefaultsAndSaysWhy()
    {
        File.WriteAllText(_file.FilePath, Broken);

        Assert.AreEqual(new Settings(), _file.Read(out string report));
        Assert.Contains("broken", report);
    }

    [TestMethod]
    public void ASaveKeepsABrokenFileAsSettingsBroken()
    {
        File.WriteAllText(_file.FilePath, Broken);

        Assert.IsTrue(_file.Save(ActiveOnly, out string report));

        Assert.AreEqual(Path.Combine(_folder, "settings.broken.json"), _file.BrokenPath);
        Assert.AreEqual(Broken, File.ReadAllText(_file.BrokenPath));
        Assert.AreEqual(ActiveOnly, _file.Read(out _));
        Assert.Contains("settings.broken.json", report);
    }

    [TestMethod]
    public void ANewerBrokenFileReplacesTheOlderOne()
    {
        File.WriteAllText(_file.BrokenPath, "the older one");
        File.WriteAllText(_file.FilePath, Broken);

        Assert.IsTrue(_file.Save(ActiveOnly, out _));

        Assert.AreEqual(Broken, File.ReadAllText(_file.BrokenPath));
    }

    [TestMethod]
    public void AGoodFileIsReplacedWithoutAKeptCopy()
    {
        File.WriteAllText(_file.FilePath, """{ "monitors": "active" }""");

        Assert.IsTrue(_file.Save(new Settings(), out _));

        Assert.AreEqual(new Settings(), _file.Read(out _));
        CollectionAssert.AreEquivalent(new[] { "settings.json" }, FileNames());
    }

    [TestMethod]
    public void AFileThatCantBeReadIsntReplaced()
    {
        File.WriteAllText(_file.FilePath, Broken);
        using (new FileStream(_file.FilePath, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.IsFalse(_file.Save(ActiveOnly, out string report));
            Assert.Contains("couldn't be saved", report);
        }

        Assert.AreEqual(Broken, File.ReadAllText(_file.FilePath));
        CollectionAssert.AreEquivalent(new[] { "settings.json" }, FileNames());
    }

    private string[] FileNames()
    {
        return Array.ConvertAll(Directory.GetFiles(_folder), path => Path.GetFileName(path));
    }
}
