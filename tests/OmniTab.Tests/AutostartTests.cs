using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Microsoft.Win32;
using OmniTab.Core;

namespace OmniTab.Tests;

/// <summary>
/// Start with Windows, each test in a key of its own under HKCU\Software\OmniTab-tests,
/// which Windows never reads; never in Windows' Run key.
/// </summary>
[TestClass]
public sealed class AutostartTests
{
    private const string TestsKey = @"Software\OmniTab-tests";
    private const string Exe = @"C:\Program Files\OmniTab\OmniTab.exe";

    // Startup apps' values as Task Manager wrote them on this PC (docs/research/startup-apps.md).
    private static readonly byte[] TurnedOff = [0x01, 0, 0, 0, 0xA1, 0x45, 0x99, 0x77, 0x32, 0x75, 0xDD, 0x01];
    private static readonly byte[] TurnedOffAfterOn = [0x03, 0, 0, 0, 0xA1, 0x45, 0x99, 0x77, 0x32, 0x75, 0xDD, 0x01];
    private static readonly byte[] TurnedOn = [0x02, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0];

    private string _key = "";
    private Autostart _autostart = new("", "");

    [TestInitialize]
    public void MakeKey()
    {
        _key = $@"{TestsKey}\{Guid.NewGuid():N}";
        _autostart = new Autostart(_key, Exe);
    }

    [TestCleanup]
    public void DeleteKey()
    {
        Registry.CurrentUser.DeleteSubKeyTree(_key, throwOnMissingSubKey: false);
        using RegistryKey? tests = Registry.CurrentUser.OpenSubKey(TestsKey);
        if (tests != null && tests.SubKeyCount == 0 && tests.ValueCount == 0)
        {
            Registry.CurrentUser.DeleteSubKey(TestsKey, throwOnMissingSubKey: false);
        }
    }

    [TestMethod]
    public void OffWithoutAKey()
    {
        Assert.IsFalse(_autostart.IsOn);
    }

    [TestMethod]
    public void OnWritesThisExeInQuotes()
    {
        _autostart.Set(true);

        Assert.IsTrue(_autostart.IsOn);
        Assert.AreEqual($"\"{Exe}\"", RunValue());
    }

    [TestMethod]
    public void OffDeletesTheRunValue()
    {
        _autostart.Set(true);
        _autostart.Set(false);

        Assert.IsFalse(_autostart.IsOn);
        Assert.IsNull(RunValue());
    }

    [TestMethod]
    public void OffWithoutAValueChangesNothing()
    {
        _autostart.Set(false);

        Assert.IsFalse(_autostart.IsOn);
        Assert.IsNull(RunValue());
    }

    [TestMethod]
    public void TheSameExeInOtherCaseIsOn()
    {
        WriteRunValue($"\"{Exe.ToUpperInvariant()}\"");

        Assert.IsTrue(_autostart.IsOn);
    }

    [TestMethod]
    public void AnotherCopysValueIsOffAndOnPointsItHere()
    {
        WriteRunValue(@"""C:\Users\Someone\Downloads\OmniTab.exe""");
        Assert.IsFalse(_autostart.IsOn);

        _autostart.Set(true);

        Assert.IsTrue(_autostart.IsOn);
        Assert.AreEqual($"\"{Exe}\"", RunValue());
    }

    [TestMethod]
    public void TheSameExeWithoutQuotesIsOff()
    {
        WriteRunValue(Exe);

        Assert.IsFalse(_autostart.IsOn);
    }

    [TestMethod]
    public void TurnedOffInTaskManagerIsOff()
    {
        _autostart.Set(true);
        WriteStartupAppsValue(TurnedOff);

        Assert.IsFalse(_autostart.IsOn);
        Assert.AreEqual($"\"{Exe}\"", RunValue());
    }

    [TestMethod]
    public void TurnedOffAfterAnEarlierOnIsOff()
    {
        _autostart.Set(true);
        WriteStartupAppsValue(TurnedOffAfterOn);

        Assert.IsFalse(_autostart.IsOn);
    }

    [TestMethod]
    public void TurnedOnInTaskManagerIsOn()
    {
        _autostart.Set(true);
        WriteStartupAppsValue(TurnedOn);

        Assert.IsTrue(_autostart.IsOn);
    }

    [TestMethod]
    public void TurnedOnInTaskManagerWithoutARunValueIsOff()
    {
        WriteStartupAppsValue(TurnedOn);

        Assert.IsFalse(_autostart.IsOn);
    }

    [TestMethod]
    public void OnAfterTaskManagersOffDeletesItsValue()
    {
        _autostart.Set(true);
        WriteStartupAppsValue(TurnedOff);

        _autostart.Set(true);

        Assert.IsTrue(_autostart.IsOn);
        Assert.IsNull(StartupAppsValue());
    }

    [TestMethod]
    public void OffDeletesStartupAppsValue()
    {
        _autostart.Set(true);
        WriteStartupAppsValue(TurnedOn);

        _autostart.Set(false);

        Assert.IsNull(RunValue());
        Assert.IsNull(StartupAppsValue());
    }

    [TestMethod]
    public void OtherValuesStay()
    {
        using (RegistryKey run = Registry.CurrentUser.CreateSubKey(_autostart.RunKey))
        {
            run.SetValue("Another app", "another.exe");
        }

        using (RegistryKey startupApps = Registry.CurrentUser.CreateSubKey(_autostart.StartupAppsKey))
        {
            startupApps.SetValue("Another app", TurnedOff, RegistryValueKind.Binary);
        }

        _autostart.Set(true);
        _autostart.Set(false);

        using RegistryKey? runAfter = Registry.CurrentUser.OpenSubKey(_autostart.RunKey);
        using RegistryKey? startupAppsAfter = Registry.CurrentUser.OpenSubKey(_autostart.StartupAppsKey);
        Assert.AreEqual("another.exe", runAfter?.GetValue("Another app"));
        CollectionAssert.AreEqual(TurnedOff, startupAppsAfter?.GetValue("Another app") as byte[]);
    }

    private string? RunValue()
    {
        using RegistryKey? run = Registry.CurrentUser.OpenSubKey(_autostart.RunKey);
        return run?.GetValue(Autostart.ValueName) as string;
    }

    private byte[]? StartupAppsValue()
    {
        using RegistryKey? startupApps = Registry.CurrentUser.OpenSubKey(_autostart.StartupAppsKey);
        return startupApps?.GetValue(Autostart.ValueName) as byte[];
    }

    private void WriteRunValue(string value)
    {
        using RegistryKey run = Registry.CurrentUser.CreateSubKey(_autostart.RunKey);
        run.SetValue(Autostart.ValueName, value);
    }

    private void WriteStartupAppsValue(byte[] value)
    {
        using RegistryKey startupApps = Registry.CurrentUser.CreateSubKey(_autostart.StartupAppsKey);
        startupApps.SetValue(Autostart.ValueName, value, RegistryValueKind.Binary);
    }
}
