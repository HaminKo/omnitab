using System;
using System.IO;

namespace OmniTab.Core;

/// <summary>
/// The settings file: read at start, saved at each change from the menu. The user's copy
/// uses <see cref="UserPath"/>; the GUI test's copy a file of its own.
/// </summary>
public sealed class SettingsFile(string path)
{
    /// <summary><c>%APPDATA%\OmniTab\settings.json</c>.</summary>
    public static string UserPath { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "OmniTab", "settings.json");

    public string FilePath { get; } = path;

    /// <summary>Where a broken file is kept before a save replaces it: settings.broken.json.</summary>
    public string BrokenPath => Path.ChangeExtension(FilePath, ".broken.json");

    // Written first, then moved over the file, so a save cut short never leaves half a file.
    private string TemporaryPath => FilePath + ".tmp";

    /// <summary>
    /// The settings in the file; the defaults when it's missing, can't be read or is broken.
    /// In <paramref name="report"/> which, and why, for the log.
    /// </summary>
    public Settings Read(out string report)
    {
        string json;
        try
        {
            json = File.ReadAllText(FilePath);
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
        {
            report = $"No settings file at {FilePath}: the defaults.";
            return new Settings();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            report = $"The settings file {FilePath} couldn't be read: the defaults. {e.Message}";
            return new Settings();
        }

        Settings settings = Settings.Parse(json, out string? problem);
        report = problem == null
            ? $"Settings file: {FilePath}."
            : $"The settings file {FilePath} is broken: the defaults. {problem}";
        return settings;
    }

    /// <summary>
    /// Saves these settings over the file. A broken file, e.g. a hand edit with a typo, is
    /// first kept as <see cref="BrokenPath"/>, in place of an older one; a file that can't be
    /// read isn't replaced. True when saved; in <paramref name="report"/> what happened, for
    /// the log.
    /// </summary>
    public bool Save(Settings settings, out string report)
    {
        string kept = "";
        try
        {
            if (IsBroken(out string? problem))
            {
                File.Move(FilePath, BrokenPath, overwrite: true);
                kept = $" The broken file is kept as {BrokenPath} ({problem}).";
            }

            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(TemporaryPath, settings.ToJson());
            File.Move(TemporaryPath, FilePath, overwrite: true);
            report = $"Saved in {FilePath}.{kept}";
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            DeleteTemporaryFile();
            report = $"The settings couldn't be saved in {FilePath}: {e.Message}{kept}";
            return false;
        }
    }

    // True when the file is there but holds no settings. Throws when it can't be read, so a
    // file that may hold something isn't replaced unseen.
    private bool IsBroken(out string? problem)
    {
        string json;
        try
        {
            json = File.ReadAllText(FilePath);
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
        {
            problem = null;
            return false;
        }

        Settings.Parse(json, out problem);
        return problem != null;
    }

    private void DeleteTemporaryFile()
    {
        try
        {
            File.Delete(TemporaryPath);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Written over by the next save.
        }
    }
}
