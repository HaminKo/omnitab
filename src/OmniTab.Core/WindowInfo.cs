namespace OmniTab.Core;

/// <summary>
/// What the app read about one top-level window, as plain data, so the filter and the
/// MRU order can be tested without real windows.
/// </summary>
public sealed record WindowInfo
{
    /// <summary>The window's handle (HWND).</summary>
    public required nint Handle { get; init; }

    /// <summary>The window that owns this one (GW_OWNER), or 0.</summary>
    public nint Owner { get; init; }

    /// <summary>
    /// The pop-up owned by this window that was active last (GetLastActivePopup):
    /// the window itself when it has none.
    /// </summary>
    public nint LastActivePopup { get; init; }

    public bool IsVisible { get; init; }

    /// <summary>Hidden by the app or by Windows (DWMWA_CLOAKED), e.g. on another virtual desktop.</summary>
    public bool IsCloaked { get; init; }

    /// <summary>WS_EX_TOOLWINDOW: a tool panel, normally not in Alt+Tab.</summary>
    public bool IsToolWindow { get; init; }

    /// <summary>WS_EX_APPWINDOW: always counts as a window of its own, even when owned.</summary>
    public bool IsAppWindow { get; init; }

    public string Title { get; init; } = "";

    public string ClassName { get; init; } = "";

    /// <summary>
    /// The name of the window's program: its file's description, such as "Google Chrome", or a
    /// Store app's own name, such as "Calculator". Read only for windows that get a tile; empty
    /// when unknown.
    /// </summary>
    public string Program { get; init; } = "";

    /// <summary>
    /// The program's file name without ".exe", such as "chrome". Read only for windows that get
    /// a tile; empty for a Store app or when unknown.
    /// </summary>
    public string ProgramFile { get; init; } = "";

    /// <summary>
    /// The monitor (HMONITOR) with most of the window, or the nearest; for a minimized
    /// window, where it was before. Read only for shown windows; 0 otherwise.
    /// </summary>
    public nint Monitor { get; init; }
}
