using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static OmniTab.NativeMethods;

namespace OmniTab;

/// <summary>Reads a window's icon for its tile (docs/research/overlay.md).</summary>
internal static class IconReader
{
    // Each message to a window's program waits at most this long; a hung program isn't
    // asked at all (SMTO_ABORTIFHUNG). Measured: 3.3 ms at most for one message.
    private const uint MessageTimeoutMs = 50;

    /// <summary>
    /// The icon the window's program set, else its window class's icon, else, for a Store
    /// app, its app's icon from the shell. Null when there's none, or the program didn't
    /// answer in time and has no class icon.
    /// </summary>
    /// <param name="hwnd">The window.</param>
    /// <param name="pixels">The size the icon is shown at, for the shell's icon.</param>
    /// <param name="slowThreads">
    /// The threads that didn't answer in time during this Alt+Tab, filled in here: their
    /// other windows share the same message queue, so they aren't asked either.
    /// </param>
    public static BitmapSource? Read(nint hwnd, int pixels, HashSet<uint> slowThreads)
    {
        nint icon = IconFromWindow(hwnd, slowThreads);
        if (icon == 0)
        {
            icon = GetClassLongPtr(hwnd, GCLP_HICON);
        }

        if (icon == 0)
        {
            icon = GetClassLongPtr(hwnd, GCLP_HICONSM);
        }

        return icon != 0 ? FromIcon(icon) : AppIcon(hwnd, pixels);
    }

    // WM_GETICON: the big icon, else the small one.
    private static nint IconFromWindow(nint hwnd, HashSet<uint> slowThreads)
    {
        uint thread = GetWindowThreadProcessId(hwnd, out _);
        if (slowThreads.Contains(thread))
        {
            return 0;
        }

        foreach (nint type in (ReadOnlySpan<nint>)[ICON_BIG, ICON_SMALL2])
        {
            if (SendMessageTimeoutW(hwnd, WM_GETICON, type, 0, SMTO_ABORTIFHUNG, MessageTimeoutMs, out nint icon) == 0)
            {
                slowThreads.Add(thread);
                return 0;
            }

            if (icon != 0)
            {
                return icon;
            }
        }

        return 0;
    }

    private static BitmapSource? FromIcon(nint icon)
    {
        try
        {
            // A copy: the icon belongs to the window's program and isn't destroyed here.
            BitmapSource image = Imaging.CreateBitmapSourceFromHIcon(icon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            image.Freeze();
            return image;
        }
        catch (Exception e) when (e is ExternalException or ArgumentException)
        {
            // The icon was destroyed meanwhile, e.g. with its window.
            return null;
        }
    }

    // A Store app's frame window has no icon of its own; the shell gives its app's icon
    // by the app ID that the taskbar groups the window by.
    private static BitmapSource? AppIcon(nint hwnd, int pixels)
    {
        if (AppId(hwnd) is not string appId
            || SHCreateItemFromParsingName(@"shell:AppsFolder\" + appId, 0, typeof(IShellItemImageFactory).GUID, out IShellItemImageFactory factory) != 0)
        {
            return null;
        }

        try
        {
            if (factory.GetImage(new SIZE { cx = pixels, cy = pixels }, SIIGBF_ICONONLY, out nint bitmap) != 0)
            {
                return null;
            }

            try
            {
                return FromBitmap(bitmap);
            }
            finally
            {
                DeleteObject(bitmap);
            }
        }
        finally
        {
            Marshal.ReleaseComObject(factory);
        }
    }

    private static string? AppId(nint hwnd)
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

    // The shell's image is a 32-bit bitmap with premultiplied alpha. Read by hand, because
    // WPF's CreateBitmapSourceFromHBitmap drops the alpha (a black square around the icon).
    private static BitmapSource? FromBitmap(nint bitmap)
    {
        if (GetObjectW(bitmap, Marshal.SizeOf<BITMAP>(), out BITMAP info) == 0 || info.bmBitsPixel != 32)
        {
            return null;
        }

        // Measured positive; the sign of a bitmap's height only tells which row comes first.
        int width = info.bmWidth;
        int height = Math.Abs(info.bmHeight);
        if (width <= 0 || height == 0)
        {
            return null;
        }

        // A negative height asks for the top row first, as BitmapSource wants it.
        BITMAPINFOHEADER header = new()
        {
            biSize = Marshal.SizeOf<BITMAPINFOHEADER>(),
            biWidth = width,
            biHeight = -height,
            biPlanes = 1,
            biBitCount = 32,
        };
        byte[] pixels = new byte[width * height * 4];
        nint screen = GetDC(0);
        int lines = GetDIBits(screen, bitmap, 0, (uint)height, pixels, ref header, DIB_RGB_COLORS);
        ReleaseDC(0, screen);
        if (lines != height)
        {
            return null;
        }

        BitmapSource image = BitmapSource.Create(width, height, 96, 96, PixelFormats.Pbgra32, null, pixels, width * 4);
        image.Freeze();
        return image;
    }
}
