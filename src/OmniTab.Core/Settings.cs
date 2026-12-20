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
/// <c>{ "monitors": "all" | "active", "activeMonitor": "cursor" | "foreground", "allWindowsKey": "tab",
/// "ownWindowsKey": "backtick", "background": "seeThrough" | "blurred" | "solid", "colours": "followWindows" | "dark" | "light" }</c>,
/// the keys a <see cref="Hotkey"/> each. A key left out keeps its default; a new
/// <see cref="Settings"/> holds the defaults. Read and saved by <see cref="SettingsFile"/>.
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

    /// <summary>The hotkey that opens the switcher with every window on each panel.</summary>
    public Hotkey AllWindowsKey { get; init; } = Hotkey.Tab;

    /// <summary>
    /// The hotkey that opens the switcher with the window filter: each monitor's panel lists only
    /// its own windows, and the selection follows the mouse.
    /// </summary>
    public Hotkey OwnWindowsKey { get; init; } = Hotkey.Backtick;

    public PanelBackground Background { get; init; }

    public PanelColours Colours { get; init; }

    // The window filter's setting before the two hotkeys (To do 16), still read from an older
    // file and never written. On, the hotkeys' defaults swap, so Alt+Tab goes on listing each
    // monitor's own windows. Parse sets it back to false, so it never tells two settings apart.
    [JsonInclude]
    [JsonPropertyName("onlyWindowsOnThisMonitor")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    private bool OldWindowFilter { get; init; }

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
                // A file written before the hotkeys has neither key; one edited by hand with
                // both the old value and the defaults' keys swaps too.
                if (settings.OldWindowFilter)
                {
                    bool defaultKeys = settings.AllWindowsKey == Hotkey.Tab && settings.OwnWindowsKey == Hotkey.Backtick;
                    settings = settings with
                    {
                        OldWindowFilter = false,
                        AllWindowsKey = defaultKeys ? Hotkey.Backtick : settings.AllWindowsKey,
                        OwnWindowsKey = defaultKeys ? Hotkey.Tab : settings.OwnWindowsKey,
                    };
                }

                if (settings.AllWindowsKey == settings.OwnWindowsKey && settings.AllWindowsKey != Hotkey.None)
                {
                    problem = $"allWindowsKey and ownWindowsKey are both {Hotkeys.Describe(settings.AllWindowsKey)}; one key can open only one of them.";
                    return new Settings();
                }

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

    /// <summary>
    /// These settings with this key for all windows. A key the other hotkey has goes to the
    /// other, so the two swap and never share one (off isn't shared, so it doesn't swap).
    /// </summary>
    public Settings WithAllWindowsKey(Hotkey key)
    {
        return key != Hotkey.None && key == OwnWindowsKey
            ? this with { AllWindowsKey = key, OwnWindowsKey = AllWindowsKey }
            : this with { AllWindowsKey = key };
    }

    /// <summary>These settings with this key for each monitor's own windows; see <see cref="WithAllWindowsKey"/>.</summary>
    public Settings WithOwnWindowsKey(Hotkey key)
    {
        return key != Hotkey.None && key == AllWindowsKey
            ? this with { OwnWindowsKey = key, AllWindowsKey = OwnWindowsKey }
            : this with { OwnWindowsKey = key };
    }

    /// <summary>The hotkeys in words, for the log: "all windows with Alt+Tab, each monitor's own with Alt+`".</summary>
    public string DescribeHotkeys()
    {
        static string With(string windows, Hotkey key) => key == Hotkey.None ? $"no hotkey for {windows}" : $"{windows} with {Hotkeys.Describe(key)}";
        return $"{With("all windows", AllWindowsKey)}, {With("each monitor's own", OwnWindowsKey)}";
    }

    /// <summary>The settings in words, for the log.</summary>
    public string Describe()
    {
        string monitors = Monitors == MonitorMode.All ? "a panel on every monitor"
            : ActiveMonitor == ActiveMonitorMode.Cursor ? "one panel, on the mouse's monitor"
            : "one panel, on the monitor of the window in front (or the mouse's)";
        string windows = DescribeHotkeys();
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
