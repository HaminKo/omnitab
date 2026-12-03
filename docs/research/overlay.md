# The switcher's overlay window

What the overlay window is made of, and what was measured about it. Step B of To do 3 built it; steps C and D and To do 5 and 7 add to it.

## Window types and DWM thumbnails (measured 2026-12-02, To do 3 step B)
Setup: a throwaway WPF program (PerMonitorV2), four 600x450 px windows on the primary monitor (150 %). Each was WS_EX_NOACTIVATE and WS_EX_TOOLWINDOW, topmost, ShowActivated=false, with DWMWA_WINDOW_CORNER_PREFERENCE = DWMWCP_ROUND. Each showed a DwmRegisterThumbnail of the window in front (a browser, source size 3840x2088), and had a red WPF square overlapping the thumbnail's corner. Screenshot with BitBlt and CAPTUREBLT after 2 s.

| Window | Thumbnail | See-through | Rounded corners |
|---|---|---|---|
| A: WPF `AllowsTransparency` (a layered window), background 80 % #202020 | yes | yes | yes |
| B: normal window, `DwmExtendFrameIntoClientArea` with -1 margins, WPF's composition background transparent, content 80 % #202020 | yes | yes | yes |
| C: opaque #202020 | yes | no | yes |
| D: B plus DWMWA_SYSTEMBACKDROP_TYPE = DWMSBT_TRANSIENTWINDOW (acrylic) and dark mode | yes | no: a flat grey | yes |

- See-through, measured as the spread (standard deviation) of brightness in a 15 px strip of each window's margin: A 2.4, B 2.6, C 1.0, D 0.0. The desktop behind measured 7.5 to 7.9. With 20 % of the background showing, about 1.6 more spread than C was expected.
- The thumbnail covered the red WPF square in all four: DWM draws a thumbnail on top of the window's own content. So the selection border, icon and title go around the thumbnail, never over it.
- All four got DWM's rounded corners and a 1 px light-grey border, Windows' default for inactive windows. DWMWA_BORDER_COLOR could change it (To do 7).
- The window in front stayed in front after all four were shown: these settings don't take the focus.
- Acrylic on a window that is never active shows only its flat fallback colour. This backs the 2026-12-01 decision (docs/decisions.md). For To do 7: Mica is likely the same (untested). Other tools blur behind inactive windows with the undocumented SetWindowCompositionAttribute (general knowledge, untested).
- Not covered: one source window, one monitor at 150 %, no minimized window (step C).

Chosen: B (docs/decisions.md, 2026-12-02).

## How the overlay is built (To do 3 step B)
- `Overlay` (src/OmniTab): one WPF window, made once at startup on the primary monitor, at (0, 0), so its DPI scale never changes when it's placed there. Other monitors come in To do 5.
- Not activating: WS_EX_NOACTIVATE and WS_EX_TOOLWINDOW, ShowActivated=false, and WM_MOUSEACTIVATE answered with MA_NOACTIVATE. Topmost.
- Placed with SetWindowPos in physical pixels, centred in the primary monitor's work area. Placed again after WPF's Show(), which also puts it above the taskbar.
- `TileLayout` (Core) works in physical pixels; WPF's elements get pixels / scale, where the scale comes from GetDpiForWindow.
- Window sizes: DWMWA_EXTENDED_FRAME_BOUNDS, the visible frame without the invisible resize borders. For a minimized window, the restored size from GetWindowPlacement. A window minimized from maximized therefore gets its restored shape, not the maximized one. The restored size also includes the invisible resize borders (about 7 px a side at 100 %), so the shape is a little off. Both left as is; step C reads thumbnail sizes anyway.
- Selection colour: WPF's `SystemColors.AccentColorLight2` (new in .NET 9), the accent shade WinUI uses on dark backgrounds. Read at every Alt+Tab.
- Panel colour: #202020 at 90 %. Measured with a throwaway harness on the real overlay: exactly 10 % of the screen behind shows through, but white text behind it is still faintly readable, which acrylic's blur would hide (To do 7). 80 % was tried first and was too distracting.
- Shown 100 ms after Alt+Tab by a DispatcherTimer. Hidden before the switch, so it isn't over the window coming to the front.
- Measured with 5 and 28 made-up windows at 150 %: the panel was centred, 28 tiles fitted in 5 rows, and the window in front kept the focus.

## Sources
- DwmRegisterThumbnail: https://learn.microsoft.com/en-us/windows/win32/api/dwmapi/nf-dwmapi-dwmregisterthumbnail
- DwmExtendFrameIntoClientArea: https://learn.microsoft.com/en-us/windows/win32/api/dwmapi/nf-dwmapi-dwmextendframeintoclientarea
- Rounded corners: https://learn.microsoft.com/en-us/windows/apps/desktop/modernize/ui/apply-rounded-corners
- System backdrops: https://learn.microsoft.com/en-us/windows/win32/api/dwmapi/ne-dwmapi-dwm_systembackdrop_type
