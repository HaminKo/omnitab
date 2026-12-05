using System;
using System.IO;
using OmniTab.Core;

namespace OmniTab;

/// <summary>
/// <c>%APPDATA%\OmniTab\settings.json</c>, read at start and at the console command
/// <c>reload</c>; To do 6 adds writing it from the tray menu. The GUI test's copy never reads it.
/// </summary>
internal static class SettingsFile
{
    public static string FilePath { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "OmniTab", "settings.json");

    /// <summary>The settings in the file; the defaults when it's missing or broken. Prints which, and why.</summary>
    public static Settings Read()
    {
        string json;
        try
        {
            json = File.ReadAllText(FilePath);
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
        {
            Console.WriteLine($"No settings file at {FilePath}: the defaults.");
            return new Settings();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Console.WriteLine($"The settings file {FilePath} couldn't be read: the defaults. {e.Message}");
            return new Settings();
        }

        Settings settings = Settings.Parse(json, out string? problem);
        Console.WriteLine(problem == null
            ? $"Settings file: {FilePath}."
            : $"The settings file {FilePath} is broken: the defaults. {problem}");
        return settings;
    }
}
