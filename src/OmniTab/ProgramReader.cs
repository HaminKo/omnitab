using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using OmniTab.Core;
using static OmniTab.NativeMethods;

namespace OmniTab;

/// <summary>
/// Reads the program of each window that gets a tile, so a search also finds windows by their
/// program (To do 15): its file's description and file name, or a Store app's own name. The
/// names are kept by exe path and app ID while OmniTab runs, so an Alt+Tab reads only each
/// window's process and its path. Runs on the app's thread, which owns the caches.
/// </summary>
internal static class ProgramReader
{
    // Every Store app's frame window belongs to this program; the app it shows is found by the
    // window's app ID instead, as for its icon.
    private const string FrameHost = "ApplicationFrameHost";

    // The file's description by exe path; "" when it has none.
    private static readonly Dictionary<string, string> Descriptions = new(StringComparer.OrdinalIgnoreCase);

    // The app's name by app ID; only names found, so a lookup that failed (e.g. at logon,
    // before the shell is ready) is tried again at the next Alt+Tab.
    private static readonly Dictionary<string, string> AppNames = new(StringComparer.Ordinal);

    /// <summary>
    /// The windows with their program's names (<see cref="WindowInfo.Program"/> and
    /// <see cref="WindowInfo.ProgramFile"/>), in the same order. A window whose process can't
    /// be read, such as a closed one, keeps empty names: the search finds it by its title only.
    /// </summary>
    public static IReadOnlyList<WindowInfo> AddTo(IReadOnlyList<WindowInfo> windows)
    {
        // A program's windows share its process: its path is read once.
        Dictionary<uint, string> paths = [];
        return windows.Select(window => WithProgram(window, paths)).ToList();
    }

    private static WindowInfo WithProgram(WindowInfo window, Dictionary<uint, string> paths)
    {
        if (GetWindowThreadProcessId(window.Handle, out uint process) == 0)
        {
            return window;
        }

        if (!paths.TryGetValue(process, out string? path))
        {
            path = PathOf(process);
            paths[process] = path;
        }

        if (path.Length == 0)
        {
            return window;
        }

        string file = Path.GetFileNameWithoutExtension(path);
        return file.Equals(FrameHost, StringComparison.OrdinalIgnoreCase)
            ? window with { Program = AppName(window.Handle) }
            : window with { Program = Description(path), ProgramFile = file };
    }

    // The exe's full path; "" when the process can't be opened, e.g. one whose access list
    // refuses the user (SYSTEM's csrss, another user's program). The limited right is enough
    // for a program run as administrator and for protected processes.
    private static string PathOf(uint process)
    {
        nint handle = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, process);
        if (handle == 0)
        {
            return "";
        }

        try
        {
            char[] buffer = new char[1024];
            uint length = (uint)buffer.Length;
            return QueryFullProcessImageNameW(handle, 0, buffer, ref length) ? new string(buffer, 0, (int)length) : "";
        }
        finally
        {
            CloseHandle(handle);
        }
    }

    // The file's description from its version info, such as "Google Chrome"; "" without one.
    private static string Description(string path)
    {
        if (!Descriptions.TryGetValue(path, out string? description))
        {
            try
            {
                description = FileVersionInfo.GetVersionInfo(path).FileDescription?.Trim() ?? "";
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
            {
                description = "";
            }

            Descriptions[path] = description;
        }

        return description;
    }

    // A Store app's name, such as "Calculator", by its frame window's app ID; "" without one.
    private static string AppName(nint hwnd)
    {
        if (ShellApps.IdOf(hwnd) is not string appId)
        {
            return "";
        }

        if (!AppNames.TryGetValue(appId, out string? name))
        {
            name = ShellApps.NameOf(appId);
            if (name == null)
            {
                return "";
            }

            AppNames[appId] = name;
        }

        return name;
    }
}
