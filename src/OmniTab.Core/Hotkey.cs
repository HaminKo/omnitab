using System.Collections.Generic;

namespace OmniTab.Core;

/// <summary>
/// A key that opens the switcher with Alt held (Shift with it goes backwards). Only keys that
/// neither type into the search nor belong to Windows' own Alt shortcuts: letters and digits
/// type the search and open menus with Alt, F4, Space, Esc and Enter are Windows' or the
/// switcher's (docs/decisions.md). The names say the key on a US layout.
/// </summary>
public enum Hotkey
{
    /// <summary>Off: Alt with the key stays the program's, or Windows' for Tab.</summary>
    None,

    Tab,

    /// <summary>The key left of 1: ` and ~ on a US layout.</summary>
    Backtick,

    Minus,

    /// <summary>= and + on a US layout.</summary>
    Equal,

    LeftBracket,
    RightBracket,
    Semicolon,

    /// <summary>' and " on a US layout.</summary>
    Quote,

    Comma,
    Period,
    Slash,
    Backslash,
}

/// <summary>The keys of <see cref="Hotkey"/>.</summary>
public static class Hotkeys
{
    /// <summary>The hotkey's virtual-key code (WinUser.h); -1 for <see cref="Hotkey.None"/>, which no key has.</summary>
    public static int VirtualKey(Hotkey hotkey)
    {
        return hotkey switch
        {
            Hotkey.Tab => VirtualKeys.Tab,
            Hotkey.Backtick => 0xC0, // VK_OEM_3
            Hotkey.Minus => 0xBD, // VK_OEM_MINUS
            Hotkey.Equal => 0xBB, // VK_OEM_PLUS
            Hotkey.LeftBracket => 0xDB, // VK_OEM_4
            Hotkey.RightBracket => 0xDD, // VK_OEM_6
            Hotkey.Semicolon => 0xBA, // VK_OEM_1
            Hotkey.Quote => 0xDE, // VK_OEM_7
            Hotkey.Comma => 0xBC, // VK_OEM_COMMA
            Hotkey.Period => 0xBE, // VK_OEM_PERIOD
            Hotkey.Slash => 0xBF, // VK_OEM_2
            Hotkey.Backslash => 0xDC, // VK_OEM_5
            _ => -1,
        };
    }

    /// <summary>The keys the settings window offers, in its order: every key, then off.</summary>
    public static IReadOnlyList<Hotkey> Choices { get; } =
    [
        Hotkey.Tab, Hotkey.Backtick, Hotkey.Minus, Hotkey.Equal, Hotkey.LeftBracket, Hotkey.RightBracket,
        Hotkey.Semicolon, Hotkey.Quote, Hotkey.Comma, Hotkey.Period, Hotkey.Slash, Hotkey.Backslash, Hotkey.None,
    ];

    /// <summary>The key without Alt, as the settings window's list names it: "Tab", "`", or "Off".</summary>
    public static string KeyName(Hotkey hotkey)
    {
        return hotkey switch
        {
            Hotkey.None => "Off",
            Hotkey.Tab => "Tab",
            Hotkey.Backtick => "`",
            Hotkey.Minus => "-",
            Hotkey.Equal => "=",
            Hotkey.LeftBracket => "[",
            Hotkey.RightBracket => "]",
            Hotkey.Semicolon => ";",
            Hotkey.Quote => "'",
            Hotkey.Comma => ",",
            Hotkey.Period => ".",
            Hotkey.Slash => "/",
            Hotkey.Backslash => "\\",
            _ => hotkey.ToString(),
        };
    }

    /// <summary>The hotkey as the log names it: "Alt+Tab", "Alt+`", or "off".</summary>
    public static string Describe(Hotkey hotkey)
    {
        return hotkey == Hotkey.None ? "off" : $"Alt+{KeyName(hotkey)}";
    }
}
