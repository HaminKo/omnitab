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
- Acrylic on a window that is never active shows only its flat fallback colour. This backs the 2026-12-01 decision (docs/decisions.md). For To do 7: Mica is likely the same (untested). Other tools blur behind inactive windows with the undocumented SetWindowCompositionAttribute (general knowledge, untested). **Changed in To do 7 step A:** sent WM_NCACTIVATE before it shows, the same window does blur ("A blurred background on a panel that's never active" below).
- Not covered: one source window, one monitor at 150 %, no minimized window (step C).

Chosen: B (docs/decisions.md, 2026-12-02).

## Thumbnail sizes and minimized windows (measured 2026-12-02, To do 3 step C)
Setup: a throwaway WPF program (PerMonitorV2) on the primary monitor (150 %). Six test windows of 960x600 px (window rect): WPF and GDI (WinForms), normal, minimized and maximized; one with its thumbnail registered before it was minimized. They were shown on an opaque magenta window, 1:1 in shape. Screenshot after 1.5 s. Windows' "Save taskbar thumbnail previews" (AlwaysHibernateThumbnails) was not set, Windows' default.
- DwmQueryThumbnailSourceSize gives the visible frame, the same as DWMWA_EXTENDED_FRAME_BOUNDS: 942x591 for a 960x600 window rect, and 2560x1528 for a maximized window whose window rect is 2582x1550. A thumbnail without a source rectangle fills its destination exactly: no magenta at any edge. So the invisible resize borders need no cropping.
- Minimized windows have a thumbnail: their last image, at full size, WPF and GDI alike, whether registered before or after minimizing. The source size stays the visible size from before. So no large icon is needed for them (the to-do's fallback).
- With a source rectangle (DWM_TNP_RECTSOURCE), a minimized window shows its minimized self instead: a caption bar with icon and title. OmniTab sets none.
- A window minimized from maximized: source size 2560x1528 (its maximized image), while its restored size is 600x1350. So the layout uses the thumbnail's source size, not the window's size. This replaces step B's "Window sizes" below.
- Thumbnails have square corners.
- On the owner's 31 real windows, with the overlay hidden: registering all thumbnails and reading their sizes took 6.1 ms the first time and 1.3 to 2.0 ms after; unregistering took 0.6 to 1.5 ms more. Every registration worked.

## Window icons (measured 2026-12-02, To do 3 step C)
Setup: the same throwaway program read the icons of the switcher's windows on the owner's PC (31 windows, then 32 with Calculator), and drew them into a contact sheet on #202020.
- WM_GETICON (ICON_BIG, then ICON_SMALL2) gave an icon for 11 of 31: Explorer, OBS, Task Manager, PowerShell's console, a WinForms app and others. One dialog had only the small icon.
- The window class's icon (GCLP_HICON, then GCLP_HICONSM) gave one for the other 20: Chrome, VS Code, Discord, Notepad, a Java game (Java's generic window icon), and others. So every Win32 window got an icon from these two.
- Calculator (a Store app, `ApplicationFrameWindow`): neither. Its app ID (AUMID, `Microsoft.WindowsCalculator_8wekyb3d8bbwe!App`) is on the frame window (SHGetPropertyStoreForWindow, PKEY_AppUserModel_ID). `shell:AppsFolder\<AUMID>` through IShellItemImageFactory gives the right icon, with alpha. The program file (ApplicationFrameHost.exe) has only a generic window icon.
- The program file's icon through the shell worked for all 32 windows, but was never needed. Not built.
- Sizes: the big icons mostly looked 48 px, some 32 px (seen in the contact sheet, not measured).
- Time, measured: ICON_BIG, then ICON_SMALL2 only if that gave none, then the class icons, plus making the WPF images: 11 to 18 ms for 32 windows; the slowest single message took 3.3 ms. In a first pass that sent all three messages to every window, one message to Task Manager took 35 ms. The shell: 89 to 126 ms for the first image in a process (the shell starting up), then 1 to 37 ms each.

## How the overlay is built (To do 3 step B)
- ~~`Overlay` (src/OmniTab): one WPF window, made once at startup on the primary monitor, at (0, 0), so its DPI scale never changes when it's placed there. Other monitors come in To do 5.~~ Replaced in To do 5 step A: one per monitor (below, "One panel per monitor").
- Not activating: WS_EX_NOACTIVATE and WS_EX_TOOLWINDOW, ShowActivated=false, and WM_MOUSEACTIVATE answered with MA_NOACTIVATE. Topmost.
- Placed with SetWindowPos in physical pixels, centred in the primary monitor's work area. Placed again after WPF's Show(), which also puts it above the taskbar.
- `TileLayout` (Core) works in physical pixels; WPF's elements get pixels / scale, where the scale comes from GetDpiForWindow.
- ~~Window sizes: DWMWA_EXTENDED_FRAME_BOUNDS, the visible frame without the invisible resize borders. For a minimized window, the restored size from GetWindowPlacement. A window minimized from maximized therefore gets its restored shape, not the maximized one. The restored size also includes the invisible resize borders (about 7 px a side at 100 %), so the shape is a little off. Both left as is; step C reads thumbnail sizes anyway.~~ Replaced in step C: the thumbnail's source size (above).
- Selection colour: WPF's `SystemColors.AccentColorLight2` (new in .NET 9), the accent shade WinUI uses on dark backgrounds. Read at every Alt+Tab. **Added in To do 7 step A:** in light colours `AccentColorDark1`, the shade WinUI uses on light backgrounds.
- Panel colour: #202020 at 90 %. Measured with a throwaway harness on the real overlay: exactly 10 % of the screen behind shows through, but white text behind it is still faintly readable, which acrylic's blur would hide (To do 7). 80 % was tried first and was too distracting.
- Shown 100 ms after Alt+Tab by a DispatcherTimer. Hidden before the switch, so it isn't over the window coming to the front.
- Measured with 5 and 28 made-up windows at 150 %: the panel was centred, 28 tiles fitted in 5 rows, and the window in front kept the focus.

## Thumbnails and icons (To do 3 step C)
- `Overlay.Prepare` registers a DWM thumbnail per window while the panel is still hidden, and lays the tiles out by the thumbnails' source sizes. `Dismiss` hides the panel, then unregisters them. The grey slot stays under each thumbnail: it shows where DWM couldn't make one.
- `IconReader`: WM_GETICON (ICON_BIG, then ICON_SMALL2; SendMessageTimeout, 50 ms, SMTO_ABORTIFHUNG; a thread that times out isn't asked again for its other windows in the same Alt+Tab), then the class icons, then for a Store app its icon from the shell by its app ID. Read in `Reveal`, so a quick Alt+Tab doesn't read them. 16 DIP, left of the title; the place stays empty without an icon, so titles line up.
- Measured with the real overlay over the owner's 33 windows at 150 % (a throwaway program linking the real files; Calculator open, and a WPF test window minimized from maximized): Prepare 4 to 7 ms, Reveal (icons and the first drawing) 22 ms; the first time in the process 20 ms and 133 ms. Again after the review's fixes, without Calculator (32 windows): Prepare 4 to 6 ms, Reveal 7 ms; the first time 19 and 47 ms. Every window had a thumbnail; minimized ones showed their last image, the one minimized from maximized was monitor-shaped. Calculator had its icon.
- A window started minimized, never drawn (measured, a WPF and a WinForms test window): DWM gives a source size of 300x179 for both, not their restored sizes (960x600 and 1350x450). So its tile has a normal shape but not its own. Left as is: the window's own size can't be told apart from this default.
- Seen in the screenshot, not built: the WPF test window had no icon at all (none from the window, the class or an app ID); the program file's icon would cover it, but none of the owner's real windows needed it. A tiny window (48x48 px) is scaled up to fill its tile.
- Not covered: windows on other monitors at other scales (To do 5), a hung program (its icon is skipped by SMTO_ABORTIFHUNG; general knowledge, untested). Whether SHGetPropertyStoreForWindow can block on a hung program is untested (general knowledge says it reads the window's properties without a message).

## Putting an overlay on another monitor (measured 2026-12-03, To do 5 step A)
Setup: a throwaway WPF program (PerMonitorV2) like the overlay (no border, not activating, topmost). First run: all three monitors at 150 %. Later the same day the right monitor was 1920x1080 at 100 % again (docs/local.md), and the probe ran again with it as the target.
- A window made at (0, 0) of the primary, moved to another monitor with SetWindowPos while hidden, then shown with WPF's Show(): it stays where SetWindowPos put it, also at negative coordinates. WPF's Left and Top follow the move (pixels divided by its scale). So WPF doesn't move the overlay back.
- **Windows changes a hidden window's scale at once, WPF only at Show().** Moved while hidden from the primary (150 %) to the 100 % monitor: WM_DPICHANGED (96) arrives during SetWindowPos, GetDpiForWindow says 96 from then on, and the window takes the suggested size (300x150 became 200x100). But WPF's own scale (VisualTreeHelper.GetDpi) stays 1.50 until Show(), where WPF raises its DpiChanged (1.50 to 1.00) before Show() returns. After that the window keeps 1.00 while hidden.
- A WPF Window whose Left and Top are set before its handle is made lands on the target monitor (GetDpiForWindow 96 at once), but WPF's scale is also 1.50 until Show(). An HwndSource made at a pixel position has WPF's scale 1.00 from the start.
- With the real overlay files and the owner's 39 windows on three monitors (one at 100 %), the first Alt+Tab after the panels were made laid out the 100 % panel at WPF's stale 1.50; after Reveal its scale was 1.00, so `OnDpiChanged` had refitted it. Later Alt+Tabs: 1.00 from the start.
- So the overlay stays a WPF Window: it lays out at the monitor's scale and stretches the canvas by monitor scale / WPF's scale (`FitToScale`), which is 1 except for the first showing of a new panel on a monitor at another scale than the primary's. The screenshots' `scale` picture checks how that first showing looks.

## One panel per monitor (To do 5 step A)
- `Overlays` (src/OmniTab) keeps one `Overlay` per monitor, made at start. At each Alt+Tab it reads the monitors again (`MonitorReader`: EnumDisplayMonitors, GetMonitorInfo, GetDpiForMonitor; 1.7 ms) and makes the panels again when anything differs: a monitor plugged in or out, its place, work area or scale, or another primary. So a panel never changes monitor or scale while it lives, except at its first showing (above). **Added in To do 5 step D:** at WM_DISPLAYCHANGE (`DisplayWatcher`) an open switcher hides at once and shows again 300 ms later, with panels made again for the monitors then, so a monitor plugged in or out never leaves a panel showing on the old layout; a scale or work-area change while it's open is left (docs/decisions.md, 2026-12-06). **Added in To do 11 step B (2026-12-08):** with the switcher closed, the monitors are read again 1 s after the last WM_DISPLAYCHANGE or work-area change (WM_SETTINGCHANGE with SPI_SETWORKAREA, also from `DisplayWatcher`; each logged with its time), and the panels made again then if they differ, so the next Alt+Tab doesn't (it took about 200 ms on four monitors; below). The log says "Monitors read again 1 s after the last change: unchanged, the panels kept" or "they differed, the panels made again", with its time; the "panels were made again" lines come just above it. Each change starts the 1 s again. With the switcher open at that moment, it waits until the switcher closes (checked every 1 s), so an open switcher's panels never change under it; an Alt+Tab within the 1 s makes the panels itself, as before. Also while paused.
- Each `Overlay` is made at (0, 0) and moved, still hidden, to its monitor's work area. It lays out with its monitor's scale (`TileMetrics.ForScale`) and centres in that work area.
- Icons are read once per Alt+Tab, at the largest monitor scale's size, and shared by all panels; WPF shrinks them on a monitor at a smaller scale (in the 100 % screenshot they look fine).
- Up and Down follow the rows of the panel on the mouse's monitor (`Overlays.Rows`), else of the first panel with tiles. **Changed in To do 5 step C:** the rows of `SwitcherLists.Active`, the panel on the mouse's monitor (below).
- A click on any panel's tile switches (they all show the same list). **Changed in To do 5 step C:** each panel may list other windows; a click reports its tile's window.

## The window filter (To do 5 step C)
- `SwitcherLists` (Core) holds the open switcher: one `PanelList` per panel (its monitor, its windows, its `Selection`) and the active panel, the one on the mouse's monitor. Without the filter every panel lists the whole list and they share one `Selection`; with it each lists the windows whose `WindowInfo.Monitor` is its monitor and has its own `Selection`, started one step from the window in front if that's on its monitor, else on its first window. A window on a monitor without a panel is left out.
- A window's monitor: MonitorFromWindow (nearest) when the window is read, only for shown windows. The tile's own window counts, so a group whose tile is a dialog on another monitor is on the dialog's.
- The mouse's monitor is read every 50 ms while the switcher is open with the filter and more than one panel (a DispatcherTimer), and again at every key, so Tab or releasing Alt never acts on the panel the mouse just left. Only the active panel shows its selection; a panel whose monitor has no windows shows the line "No windows on this monitor" (TextBlock measured, plus 24 DIP padding, centred), and releasing Alt there switches to nothing.
- `Overlays` reads each window's icon once, keyed by its handle, and gives each panel its own list's icons.

## Time to open on three monitors (measured 2026-12-03, To do 5 step A)
A throwaway program linking the real files (Overlays, Overlay, MonitorReader, IconReader, WindowReader), the owner's 39 windows, three monitors (two at 150 %, one at 100 %), five Alt+Tabs in a row, each panel shown about 150 ms:
- Reading the monitors: 1.7 ms. Making the three panels at start: 405 ms (the first WPF windows in the process).
- First Alt+Tab: reading the windows 10 ms, Prepare (117 thumbnails, three layouts) 41 ms, Reveal (39 icons read once, three panels drawn) 317 ms, Dismiss 12 ms.
- Next four: reading 1 to 2 ms, Prepare 17 to 24 ms, Reveal 52 to 64 ms, Dismiss 13 to 19 ms.
- One panel (To do 3, 32 windows): Prepare 4 to 6 ms, Reveal 7 ms. So three panels cost about 4x for Prepare and 8x for Reveal; Prepare stays well inside the 100 ms before the panels show. No limit on panels or thumbnails is needed at this size.

## Time to open after plugging in a monitor (measured 2026-12-06, To do 5 step D)
The owner's OmniTab console, four monitors, about 560 to 585 top-level windows, 20 tiles. Each number is the "read, thumbnails made and panels laid out" time of one Alt+Tab:
- Right after plugging a monitor in: 2,329 ms, then 537 ms one second later; both made the panels again for 4 monitors, so the monitors still changed between the two (which part changed wasn't logged).
- Right after unplugging one: 111 ms, panels made again for 3 monitors.
- Normal Alt+Tabs, monitors unchanged: 19 to 22 ms (4 runs).
- Cause of the slow ones not known: the log line lumps reading the windows, the thumbnails and making the panels. Guess, not measured: Windows was still setting up the new monitor. Not fixed in step D (only the first one or two Alt+Tabs after a change; the switch still works).
- **Added in To do 11 step A (2026-12-08), measuring only:** the log splits the time. The Alt+Tab line: waiting for the app's thread (from the hook's key press), windows read (with the MRU order), monitors read (this includes making the panels again), thumbnails and layout. A "panels were made again" line just above it: making the new panels, closing the old ones, and the monitors that differed ("Gone" and "New"; the same handle under both means only its place, work area or scale changed). Each WM_DISPLAYCHANGE gets a line with its time in ms, also with the switcher closed. The "Switcher shown" line: icons read, panels drawn. Possible causes this tells apart: (1) WPF rebuilding its drawing after a display change, so new panels or their first drawing wait; (2) Windows' compositor still busy, so per-window calls wait (reading about 560 windows, the thumbnails); (3) the monitors changing for a second or more (the taskbar moving, new handles), so the panels are made twice. Baseline, measured 2026-12-08 with the published step A build, four monitors, about 612 top-level windows, 35 tiles: the first Alt+Tab after start 61 ms (windows 10, monitors 1, thumbnails and layout 51, waited 1), shown in 111 ms (icons 16, drawing 95); the next two 11 and 15 ms (windows 2 to 3, monitors 0 to 1, thumbnails and layout 9 to 12, waited 0), shown in 34 and 46 ms. Plug-in results: not yet (the owner couldn't plug a monitor in that day; the published copy logs the next one).
- **Measured 2026-12-08 (To do 11 step A), a software stand-in, not a cable:** the right monitor (1920x1080, 100 %) disconnected and connected again in Windows' Display settings, twice, with the published step A build, four monitors, about 620 top-level windows, 34 to 35 tiles. Each disconnect and each reconnect sent one WM_DISPLAYCHANGE: 02:13:30.7 and 02:13:58.9; then 02:14:17.1 and 02:14:22.3 (probably Windows' 15-second undo of the unconfirmed change and the owner's redo; a guess). No Alt+Tab while disconnected.
  - First Alt+Tab 3.3 s after the first reconnect: 204 ms in all. Monitors 183 ms, of which making 4 new panels 154 ms and closing the old ones 27 ms; windows 6 ms, thumbnails and layout 16 ms, waiting for the app's thread 0 ms. Shown: icons 129 ms, drawing 46 ms.
  - First Alt+Tab 13 s after the second reconnect: 240 ms in all. Monitors 227 ms (making 183, closing 44); windows 4, thumbnails and layout 9, waiting 0. Shown: icons 18, drawing 48.
  - The Alt+Tab after each: 17 ms and 10 ms, monitors unchanged.
  - **All four panels were made again although no monitor's place, work area or scale changed:** only Windows' monitor handles did (the first time two monitors swapped handles, the second time the right monitor got a new one). `ReadMonitors` compares the handle too.
  - So, in this stand-in, the extra time is making the panels (about 180 to 230 ms); Windows' own calls took their normal time. The 2,329 ms of 2026-12-06 did not come back, perhaps because these Alt+Tabs came 3 and 13 s after the change rather than at once, or because a cable plug-in differs (Windows sees a new device). A real cable plug-in is still unmeasured; the logging stays, so the next one shows in the log.
  - Icons took 129 ms once, but 70 ms in a normal Alt+Tab a minute later, so that number varies anyway.
- **Measured 2026-12-08 (To do 11 step B build, the reread 1 s after a change):** the owner disconnected and connected the left monitor (3840x2160 at -3840,-1440, 150 %), four monitors, about 615 to 625 top-level windows, 35 tiles. All numbers are from the log; times marked "about" are worked out from its numbers.
  - Disconnect, 03:06:44.747, one WM_DISPLAYCHANGE, no work-area change logged. The reread 1 s later made 3 panels in 195 ms and closed the old 4 in 242 ms (439 ms in all). The Alt+Tab 4.3 s later: 11 ms, monitors 0 ms. **Works as meant.**
  - Connect, 03:06:58.938, with the switcher held open since 03:06:49: it hid. Windows had removed the keyboard hook meanwhile (when exactly isn't logged): Alt's release was missed (the Alt check cancelled the switch), and at 03:06:59 the hook was installed again. Not caused by the reread, which started later.
  - The reread at about 03:06:59.95 made 4 panels in 452 ms and closed the old ones in 333 ms; the new monitor's work area was still its whole screen (3840x2160, no taskbar yet).
  - An Alt+Tab at about 03:07:00.17 (1.2 s after the connect) waited 580 ms for that reread, then found the work area changed (3840x2088: the taskbar had appeared) and made the 4 panels again: 1,331 ms making, 192 ms closing; windows read 161 ms; 1,765 ms in all, so about 2.35 s from the key press. **This is like the 2,329 ms of 2026-12-06:** after a real connect the panels are made twice (the display change, then the taskbar's work-area change 1 to 1.8 s later), and making them is slower then (452 and 1,331 ms for 4 panels, against 154 to 183 ms in the Display-settings stand-in). Why slower: not known; guess, Windows still setting up the monitor.
  - The work-area change (WM_SETTINGCHANGE, SPI_SETWORKAREA) was handled only at 03:07:03.182, at least 2.4 s after the work area had changed; OmniTab's thread was busy most of that time (the Alt+Tab above, a 511 ms switch), so when Windows sent it isn't known. The reread it started waited for the switcher to close and found nothing changed (03:07:06.239).
  - Only the left monitor differed each time (one "Gone" or "New" line), yet `MakeFor` makes every panel again.

## The look's settings (To do 7 step A)
- `PanelLook` (src/OmniTab), made at each Alt+Tab from the settings: the panel's brush (see-through: 90 % of #202020 or #F3F3F3; solid: the same, opaque; blurred: transparent, over Windows' acrylic) and the text, tile and slot colours for dark or light. Follow Windows reads `SystemUsesLightTheme` under HKCU `Software\Microsoft\Windows\CurrentVersion\Themes\Personalize` (the taskbar's mode); dark when it can't be read.
- `Overlay.Prepare` sets DWMWA_SYSTEMBACKDROP_TYPE (transient window for blurred, otherwise auto, the value a window has before it's set) and DWMWA_USE_IMMERSIVE_DARK_MODE (only for blurred in dark: it also darkens DWM's 1 px border, which the other backgrounds keep light grey as before). `Reveal` sends WM_NCACTIVATE, TRUE for blurred and FALSE otherwise, before Show().
- Screenshots (`light`, `blurred`): the default look is unchanged. Blurred over the screenshots' white backdrop with black text is a flat mid grey (the text fully blurred); white titles stay readable on it, with less contrast than on 90 % dark.

## A blurred background on a panel that's never active (measured 2026-12-06, To do 7 step A)
Setup: a throwaway WPF program (PerMonitorV2), six 480x320 px windows made like the overlay (WS_EX_NOACTIVATE and WS_EX_TOOLWINDOW, topmost, ShowActivated=false, the DWM frame extended over the window, WPF's background transparent, rounded corners), on the primary monitor (150 %). Behind them a window of black and white bands about 60 px wide, with red text across; each panel had a DWM thumbnail in its corner. The screen was captured (CopyFromScreen) 50, 150, 300, 600 and 1500 ms after showing, then the panels were hidden, shown again and captured again. Measured along rows of each panel: the brightness range (0 when nothing behind shows) and the largest step between neighbouring pixels (sharp band edges: about 25 at 90 % dark; blurred: 2).
- DWMWA_SYSTEMBACKDROP_TYPE = DWMSBT_TRANSIENTWINDOW (acrylic) with dark mode, nothing more: flat grey (range 0), as in To do 3.
- **The same, plus WM_NCACTIVATE with wParam TRUE sent to the panel before Show(): blurred** at the first capture (50 to 65 ms after showing) and every capture after, also after hiding and showing again. Range 38 to 75 (it depends on where the panel sits over the bands), largest step 2. In the picture it is Windows 11's acrylic: the bands and the red text blurred. Two runs, the same numbers.
- Sent after Show() instead: flat on the first showing, blurred from the second. FALSE then TRUE after Show(): the same. So Windows reads the frame's active state when the window shows.
- A hook answering every WM_NCACTIVATE with DefWindowProc(TRUE) made no difference: without it the panel stayed blurred through hiding and showing. **Added after the review:** another window taking the front while the panel shows (a new window, activated): still blurred 400 ms and 2 s after, with and without the hook (the same numbers as before the change, range 38 and 39).
- Light mode (DWMWA_USE_IMMERSIVE_DARK_MODE = 0): light acrylic, blurred the same way.
- The window in front stayed in front; every panel showed its thumbnail.
- The undocumented SetWindowCompositionAttribute: ACCENT_ENABLE_ACRYLICBLURBEHIND with an 80 % tint gave a faint blur (range 8.7, step 4.9); ACCENT_ENABLE_BLURBEHIND under a 60 % WPF tint fainter (4.3, 2.1). Not needed.
- Mica wasn't tried: it shows the wallpaper, not what's behind the window.
- With Windows' transparency effects off, Windows draws acrylic as a plain colour (general knowledge, not tested).

## Notifications above the panel (measured 2026-12-04, after To do 5 step A)
~~The owner saw Windows' notifications (toasts) show above the switcher's panel.~~ Wrong: what showed above it were the popups of the owner's own notification hook, normal always-on-top windows; that hook's Windows toast goes only into the notification center (no banner). See "The notification hook's popups" below. What follows stays true for Windows' own toast banners, which no case has shown above the switcher yet.
- Measured with GetWindowBand (user32, undocumented): the toast window (class `Windows.UI.Core.CoreWindow`, title `New notification`, process ShellExperienceHost) and Notification Center are in z-order band 4, the touch keyboard's host (TextInputHost) in 3, Start and Search in 6. Every topmost window EnumWindows lists, the taskbar included, is in band 1: the band of every window a normal program makes, OmniTab's panels too.
- A higher band's windows are always above a lower band's, so no `SetWindowPos(HWND_TOPMOST)` or raising again puts the panel above a toast. Windows' own Alt+Tab uses a band only Windows can use.
- The numbers match the `ZBID` list in community sources (1 desktop, 2 UI Access, 3 input host, 4 notifications, 6 Start); Microsoft doesn't document the bands.
- The only higher band a third-party program can get is UI Access (band 2): `uiAccess="true"` in the manifest, the exe signed with a certificate this PC trusts, and the exe in a secure folder (Program Files or System32). Community sources put that band near the top, above the input host's; above the notifications' is likely, not measured. UI Access also lets a program's hotkeys work while an elevated window is in front (AutoHotkey users' reports, not measured here).
- Not chosen: moving or hiding the toast window while the switcher shows. It's Windows' window, other tools may move it too, and a crash in between would leave it moved.

## The notification hook's popups (measured 2026-12-04)
The owner's notification hook (a Claude Code hook, path in docs/local.md) shows a popup on the other monitors: an always-on-top window that never takes focus, and every 500 ms puts itself back on top if a window that isn't always-on-top lies above it.
- That check never lifts it above the panels: they are always-on-top too (a stand-in with the same check, 20 s, the GUI test's panels opened 4 times: 0 lifts).
- A popup shown before Alt+Tab is under every panel, each time (the same stand-in, 4 openings).
- A popup shown while a panel shows goes above it, as a newly shown always-on-top window goes above all others (the stand-in, and the hook's own popup class).
- Fixed in the hook, not in OmniTab (decisions.md, 2026-12-04): right after showing, a popup puts itself just below the lowest shown panel, with one SetWindowPos that takes the panel as the window to go after. With the hook's own popup class: above 1 of 2 panels after showing, below both after the move. It finds the panels by their title "OmniTab switcher".
- Not measured: whether the popup can be seen above the panel for a moment between showing and moving down.
- Owner's test (2026-12-04): a test popup fired while Alt+Tab was held showed under the panels; works.

## Sources
- DWMWA_SYSTEMBACKDROP_TYPE: https://learn.microsoft.com/en-us/windows/win32/api/dwmapi/ne-dwmapi-dwm_systembackdrop_type
- WM_NCACTIVATE: https://learn.microsoft.com/en-us/windows/win32/winmsg/wm-ncactivate
- DwmQueryThumbnailSourceSize: https://learn.microsoft.com/en-us/windows/win32/api/dwmapi/nf-dwmapi-dwmquerythumbnailsourcesize
- WM_GETICON: https://learn.microsoft.com/en-us/windows/win32/winmsg/wm-geticon
- SHGetPropertyStoreForWindow: https://learn.microsoft.com/en-us/windows/win32/api/shellapi/nf-shellapi-shgetpropertystoreforwindow
- IShellItemImageFactory::GetImage: https://learn.microsoft.com/en-us/windows/win32/api/shobjidl_core/nf-shobjidl_core-ishellitemimagefactory-getimage
- DwmRegisterThumbnail: https://learn.microsoft.com/en-us/windows/win32/api/dwmapi/nf-dwmapi-dwmregisterthumbnail
- DwmExtendFrameIntoClientArea: https://learn.microsoft.com/en-us/windows/win32/api/dwmapi/nf-dwmapi-dwmextendframeintoclientarea
- Rounded corners: https://learn.microsoft.com/en-us/windows/apps/desktop/modernize/ui/apply-rounded-corners
- System backdrops: https://learn.microsoft.com/en-us/windows/win32/api/dwmapi/ne-dwmapi-dwm_systembackdrop_type
- UI Access requirements (Microsoft Q&A): https://learn.microsoft.com/en-us/answers/a/1105706
- Z-order bands (community): https://www.dev.to/alia5/overlay-windowsstore-apps-uwp-without-code-signing-2h89
- UI Access and elevated windows (community): https://deadlydog.github.io/Prevent-Admin-apps-from-blocking-AutoHotkey-by-using-UI-Access/
