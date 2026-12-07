using System.Text.Json;
using System.Text.Json.Serialization;

namespace OmniTab.Core;

/// <summary>Where the switcher's panels show.</summary>
public enum MonitorMode
{
    /// <summary>A panel on every monitor (the default).</summary>
    All,

    /// <summary>One panel, on the active monitor.</summary>
    Active,
}

/// <summary>Which monitor is the active one.</summary>
public enum ActiveMonitorMode
{
    /// <summary>The monitor the mouse is on (the default).</summary>
    Cursor,

    /// <summary>The monitor of the window in front; the mouse's when that window has no tile.</summary>
    Foreground,
}

/// <summary>The panels' background.</summary>
public enum PanelBackground
{
    /// <summary>90 % of the panel's colour, so what's behind shows faintly (the default).</summary>
    SeeThrough,

    /// <summary>Windows' acrylic: what's behind, blurred and tinted.</summary>
    Blurred,

    /// <summary>The panel's colour, nothing behind showing.</summary>
    Solid,
}

/// <summary>The panels' colours.</summary>
public enum PanelColours
{
    /// <summary>Light or dark as Windows' mode, the taskbar's, is (the default).</summary>
    FollowWindows,

    Dark,

    Light,
}

/// <summary>
/// OmniTab's settings, as in <c>%APPDATA%\OmniTab\settings.json</c>:
/// <c>{ "monitors": "all" | "active", "activeMonitor": "cursor" | "foreground", "onlyWindowsOnThisMonitor": false,
/// "background": "seeThrough" | "blurred" | "solid", "colours": "followWindows" | "dark" | "light" }</c>.
/// A key left out keeps its default; a new <see cref="Settings"/> holds the defaults. Read and
/// saved by <see cref="SettingsFile"/>.
/// </summary>
public sealed record Settings
{
    // Kind to a file edited by hand: keys and values in any case, comments and trailing
    // commas. A misspelt key makes the file broken, so it doesn't quietly do nothing.
    // Written with every key, one a line.
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    public MonitorMode Monitors { get; init; }

    public ActiveMonitorMode ActiveMonitor { get; init; }

    /// <summary>The window filter: each monitor's panel lists only its own windows.</summary>
    public bool OnlyWindowsOnThisMonitor { get; init; }

    public PanelBackground Background { get; init; }

    public PanelColours Colours { get; init; }

    /// <summary>
    /// The settings in this text. When it isn't a settings object, the defaults, and in
    /// <paramref name="problem"/> what's wrong; null when it's fine.
    /// </summary>
    public static Settings Parse(string json, out string? problem)
    {
        try
        {
            if (JsonSerializer.Deserialize<Settings>(json, Options) is Settings settings)
            {
                problem = null;
                return settings;
            }

            problem = "it holds null instead of the settings.";
        }
        catch (JsonException e)
        {
            problem = e.Message;
        }

        return new Settings();
    }

    /// <summary>The settings as the file holds them, every key written.</summary>
    public string ToJson()
    {
        return JsonSerializer.Serialize(this, Options);
    }

    /// <summary>The settings in words, for the log.</summary>
    public string Describe()
    {
        string monitors = Monitors == MonitorMode.All ? "a panel on every monitor"
            : ActiveMonitor == ActiveMonitorMode.Cursor ? "one panel, on the mouse's monitor"
            : "one panel, on the monitor of the window in front (or the mouse's)";
        string windows = OnlyWindowsOnThisMonitor ? "each monitor's own windows" : "all windows";
        string background = Background switch
        {
            PanelBackground.Blurred => "blurred",
            PanelBackground.Solid => "solid",
            _ => "see-through",
        };
        string colours = Colours switch
        {
            PanelColours.Dark => "dark",
            PanelColours.Light => "light",
            _ => "Windows' light or dark",
        };
        return $"{monitors}, {windows}, a {background} background in {colours} colours";
    }
}
