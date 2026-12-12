using System.Runtime.InteropServices;
using static OmniTab.NativeMethods;

namespace OmniTab;

/// <summary>
/// A window's app ID, and the shell's name for that app: how a Store app's frame window
/// (ApplicationFrameHost.exe) tells which app it shows (docs/research/overlay.md).
/// </summary>
internal static class ShellApps
{
    /// <summary>The shell folder of every app, by app ID, as in "shell:AppsFolder\" + ID.</summary>
    public const string Folder = @"shell:AppsFolder\";

    /// <summary>The app ID (AppUserModelID) the taskbar groups the window by; null when the window sets none.</summary>
    public static string? IdOf(nint hwnd)
    {
        if (SHGetPropertyStoreForWindow(hwnd, typeof(IPropertyStore).GUID, out IPropertyStore store) != 0)
        {
            return null;
        }

        try
        {
            if (store.GetValue(PKEY_AppUserModel_ID, out PROPVARIANT value) != 0)
            {
                return null;
            }

            try
            {
                return value.vt == VT_LPWSTR ? Marshal.PtrToStringUni(value.pointer) : null;
            }
            finally
            {
                PropVariantClear(ref value);
            }
        }
        finally
        {
            Marshal.ReleaseComObject(store);
        }
    }

    /// <summary>The app's name as the Start menu shows it, such as "Calculator"; null when the shell has none.</summary>
    public static string? NameOf(string appId)
    {
        if (SHCreateItemFromParsingName(Folder + appId, 0, typeof(IShellItem).GUID, out IShellItem item) != 0)
        {
            return null;
        }

        try
        {
            if (item.GetDisplayName(SIGDN_NORMALDISPLAY, out nint text) != 0)
            {
                return null;
            }

            try
            {
                return Marshal.PtrToStringUni(text);
            }
            finally
            {
                Marshal.FreeCoTaskMem(text);
            }
        }
        finally
        {
            Marshal.ReleaseComObject(item);
        }
    }
}
