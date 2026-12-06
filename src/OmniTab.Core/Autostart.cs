using System;
using Microsoft.Win32;

namespace OmniTab.Core;

/// <summary>
/// "Start with Windows": a value named OmniTab under the per-user Run key, which Windows
/// runs at each sign-in, holding the exe that set it. Task Manager's Startup apps (and
/// Settings &gt; Apps &gt; Startup) turn it off without touching the Run value: they write a
/// value of the same name under Explorer\StartupApproved\Run (docs/research/startup-apps.md),
/// which the tick reads too.
/// </summary>
/// <param name="registryKey">
/// The key under HKEY_CURRENT_USER that holds the Run and Explorer\StartupApproved\Run keys:
/// <see cref="WindowsKey"/> in the user's copy; one of their own, which Windows never reads,
/// in the GUI test's copy and the unit tests.
/// </param>
/// <param name="exePath">The exe Windows should start: the one running.</param>
public sealed class Autostart(string registryKey, string exePath)
{
    /// <summary>The key that holds Windows' own Run and StartupApproved keys: no admin rights needed.</summary>
    public const string WindowsKey = @"Software\Microsoft\Windows\CurrentVersion";

    /// <summary>The name of the value in both keys.</summary>
    public const string ValueName = "OmniTab";

    /// <summary>The Run key under HKEY_CURRENT_USER.</summary>
    public string RunKey => registryKey + @"\Run";

    /// <summary>Startup apps' key under HKEY_CURRENT_USER.</summary>
    public string StartupAppsKey => registryKey + @"\Explorer\StartupApproved\Run";

    /// <summary>The Run value for this exe: its path in quotes, as Windows would cut a path at a space.</summary>
    public string Command => $"\"{exePath}\"";

    /// <summary>
    /// True when Windows starts this exe at sign-in: the Run value is this exe and Startup apps
    /// hasn't turned it off. A value for another copy (another folder) counts as off. Case
    /// doesn't matter, as in Windows' paths.
    /// </summary>
    public bool IsOn
    {
        get
        {
            using RegistryKey? run = Registry.CurrentUser.OpenSubKey(RunKey);
            using RegistryKey? startupApps = Registry.CurrentUser.OpenSubKey(StartupAppsKey);
            return string.Equals(run?.GetValue(ValueName) as string, Command, StringComparison.OrdinalIgnoreCase)
                && !IsTurnedOff(startupApps?.GetValue(ValueName));
        }
    }

    /// <summary>
    /// Writes the Run value for this exe (on) or deletes it (off), then deletes Startup apps'
    /// value either way: a click wins over a "turned off" from Task Manager, and off leaves
    /// nothing behind. Throws if the registry refuses the change.
    /// </summary>
    public void Set(bool on)
    {
        using (RegistryKey run = Registry.CurrentUser.CreateSubKey(RunKey))
        {
            if (on)
            {
                run.SetValue(ValueName, Command);
            }
            else
            {
                run.DeleteValue(ValueName, throwOnMissingValue: false);
            }
        }

        using RegistryKey? startupApps = Registry.CurrentUser.OpenSubKey(StartupAppsKey, writable: true);
        startupApps?.DeleteValue(ValueName, throwOnMissingValue: false);
    }

    // Startup apps' value: 12 bytes, the first one even when on (2), odd when turned off (1 on
    // this PC, 3 after an earlier "on"), then when. No value counts as on.
    private static bool IsTurnedOff(object? value)
    {
        return value is byte[] bytes && bytes.Length > 0 && bytes[0] % 2 == 1;
    }
}
