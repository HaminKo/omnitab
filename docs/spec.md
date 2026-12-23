# Spec

The owner's spec of 2026-12-01, in the owner's words. Changes agreed later are marked **[Changed DATE: ...]**; reasons are in docs/decisions.md. Where a mark and the original text differ, the mark wins.

Build a Windows 11 Alt+Tab replacement called "OmniTab" that can show the window switcher on ALL monitors at the same time, with a setting to show it only on the active monitor instead.

## Tech stack
- C# / .NET 8, WPF, with P/Invoke for Win32 and DWM APIs. No paid dependencies. **[Changed 2026-12-01: .NET 10. WinForms only for the tray icon; MSTest is the only NuGet package.]**
- Single-instance tray app (system tray icon with a right-click menu). No main window.

## Core behavior
1. Use a low-level keyboard hook (SetWindowsHookEx with WH_KEYBOARD_LL) to catch Alt+Tab and suppress the native Windows switcher. Also handle:
   - Alt+Shift+Tab: move the selection backwards
   - Tab / arrow keys while Alt is held: move the selection
   - Releasing Alt: switch to the selected window
   - Esc while Alt is held: cancel
   - Clicking a tile with the mouse: switch to that window
   - **[Changed 2026-12-03: also closing windows from the switcher, as Windows' own Alt+Tab does: Delete on the selected tile, and an X on the tile under the mouse (To do 9).]**
   - **[Changed 2026-12-11: typing while switching narrows the tiles to titles holding the text, shown at the top of each panel. Once something is typed, releasing Alt doesn't switch: Enter or a click on a tile does, and Esc or another window coming to the front cancels. Enter also switches with Alt held (To do 14).]**
   - **[Changed 2026-12-12: the search also matches the window's program: the name in its file's details ("Google Chrome") or its file name ("chrome"), or a Store app's name (To do 15).]**
2. Get the list of windows with EnumWindows, using the same rules the real Alt+Tab uses: visible, not cloaked (DwmGetWindowAttribute DWMWA_CLOAKED), not a tool window unless it has WS_EX_APPWINDOW, owner-window logic, and no empty-title shell windows. Sort by most recently used (keep your own MRU list, updated from a SetWinEventHook EVENT_SYSTEM_FOREGROUND hook).
3. Show live window thumbnails with DwmRegisterThumbnail, plus each app's icon and window title.
4. Switch to the selected window reliably. SetForegroundWindow alone is unreliable, so use the AttachThreadInput / ALT-key-injection workaround, and restore the window first if it's minimized. **[Changed 2026-12-01: AttachThreadInput only as a fallback, because it can freeze OmniTab if the other app hangs.]**

## Display modes (tray menu + settings file)
- **All monitors (default):** open a borderless, topmost, non-activating overlay window on EVERY monitor at the same time, each showing the same switcher with the same selection. Moving the selection on one updates all of them.
- **Active monitor only:** show a single overlay on the active monitor. Add a sub-option for what counts as "active": (a) the monitor the mouse cursor is on, or (b) the monitor holding the current foreground window.
- **Window filter (separate toggle):** "Show all windows" vs "Show only windows on this monitor". With All monitors + filter on, each monitor's overlay lists only its own windows, and the selection follows the monitor the cursor is on. **[Changed 2026-12-20: no toggle; two hotkeys instead, each changeable in the settings: Alt+Tab with all windows, Alt+` with each monitor's own (To do 16).]**
- Handle per-monitor DPI correctly (PerMonitorV2 manifest) and monitors being plugged in or removed while the app is running.

## Settings & polish
- Save settings as JSON in %APPDATA%\OmniTab\settings.json.
- Tray menu: display mode, active-monitor definition, window filter **[Changed 2026-12-20: the filter has its own hotkey instead, set in the settings window (To do 16)]**, "Start with Windows" (HKCU Run key), "Pause OmniTab" (gives Alt+Tab back to Windows), Exit.
- Look should match Windows 11: Mica/acrylic background if available (fall back to semi-transparent dark), rounded corners, accent-color highlight on the selected tile. **[Changed 2026-12-01: semi-transparent dark first; Mica/acrylic is tried in To do 7.]** **[Changed 2026-12-06: semi-transparent dark stays the default; a blurred (acrylic) or solid background and light colours are settings, in a Look submenu of the tray menu.]**
- If the hook fails or the app crashes, native Alt+Tab must keep working. Never leave the Alt key stuck down.

## Known limitation to document
Because of Windows' UIPI security rules, the hook can't see keystrokes while an elevated (admin) window has focus unless OmniTab also runs elevated. Add an optional "Run as administrator" startup mode using a scheduled task with highest privileges, and explain this in the README. **[Changed 2026-12-01: the startup mode is under Later, only for a copy in Program Files. The README still explains the limitation.]**

## Deliverables
- A solution that builds with `dotnet build`, plus a `dotnet publish` profile for a self-contained single-file exe.
- README covering install, settings, the elevation caveat, and how to uninstall.
- Write the window-filtering rules and MRU ordering so they can be unit-tested, and add tests for them.
- Build it in stages: (1) hook + suppress native Alt+Tab + console-logged window list, (2) a single overlay on the primary monitor, (3) multi-monitor overlays + modes, (4) settings, tray, startup, polish. Make sure each stage runs before moving on. **[Changed 2026-12-01: seven to-dos, see docs/archive/. Stage 1 = To do 2, stage 2 = To do 3, stage 3 = To do 5, stage 4 = To dos 6 and 7.]**
