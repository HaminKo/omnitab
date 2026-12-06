# To do 6: Settings, tray menu, Start with Windows, Pause (medium)

Goal, in the user's words: "Tray menu: display mode, active-monitor definition, window filter, 'Start with Windows' (HKCU Run key), 'Pause OmniTab' (gives Alt+Tab back to Windows), Exit", with settings in `%APPDATA%\OmniTab\settings.json`.

## Problem / Goal
OmniTab runs as a tray app that remembers its settings and can start with Windows.

## Read first
- docs/spec.md, Settings & polish; what To do 5 built.
- The similar .NET project named in docs/local.md: its research on Task Manager's Startup apps switch.

## Approach
- WinForms' NotifyIcon and a menu with ticks; System.Text.Json.
- Settings file: written to a temporary file first, then swapped in; a missing, broken or newer file means defaults, never a crash.
- Pause removes the hook completely, not just ignores it. The icon shows the paused state.
- Start with Windows: the Run key, for the exe that is running. Task Manager can turn the entry off separately; show the tick as Windows really has it.
- OmniTab becomes a WinExe here, with the tray icon (docs/decisions.md): the console and its test commands `unhook` and `stall` go, and its lines (hook installed again, which way a switch worked) need another place, such as a log file in `%LOCALAPPDATA%\OmniTab`.
- Single instance: the lock exists from To do 2 (a second copy says so in the console and exits); without the console only the tray hint is left.

## Ask the user
- Stay paused after a restart? Suggested: no, pause lasts until OmniTab exits.
- A second start: suggested: a small tray notification "OmniTab is already running".
- "Start with Windows" in a build from source: suggested: allowed, pointing at the running exe.

## Test
- Claude: unit tests for reading and writing settings (missing, broken, unknown values); the GUI test changes a setting, restarts and finds it; registry tests use a key of their own, never Windows' Run key.
- User: each menu item; Pause gives Windows' Alt+Tab back at once; sign out and in with Start with Windows on.

## Progress
Answers and the design: docs/decisions.md, 2026-12-06 (the four To do 6 entries).
- [x] Step A (done 2026-12-06): a tray app.
  - Built: WinExe; LogFile (Console.SetOut in the user's copy only; UTF-8 with BOM for PowerShell 5.1; moved to omnitab.old.log at each start and at 1 MB, written on if a program holds it; a write error stops the log instead of crashing); TrayMenu (ContextMenuStrip, items by `TrayMenuItem`, `Click` = PerformClick) and TrayIcon (drawn at SmallIconSize); message box for a second start; crashes logged; `unhook`, `stall` and the command reader removed.
  - Exit runs through `Dispatcher.InvokeAsync`, after the click: shutting down disposes the menu. WinForms' dialog for an error in its code is off (`ThrowException`), so such an error ends OmniTab like any other.
  - `WindowsFormsHost.EnableWindowsFormsInterop()` at start, on the review's advice, for the menu's keys in WPF's loop. With it Esc, Down and Enter work in the menu (the owner's test); not tried without it.
  - `Get-Content -Wait` doesn't stop the log from being moved (measured once); it then keeps reading the moved file (the guide says to start it again).
  - GUI test: `MenuMessage` (WM_APP + 4) clicks an item in the test copy's menu; the last step clicks Exit and checks exit code 0.
  - For step B: add the items to `TrayMenuItem` and TrayMenu (ticks set in the strip's Opening event); the test copy gets its own settings file; the owner found the tray icon under the ^ arrow (Windows 11 hides new icons there).
- [ ] Step B: the settings in the menu. Settings saved (Core: to JSON; SettingsFile: a temporary file swapped in, a broken file kept as settings.broken.json); the display items with ticks, read again when the menu opens; the test copy's own settings file in `%TEMP%\omnitab-gui`. Unit tests: save and read back; missing, broken, unknown values. GUI test: "The active monitor only" from the menu gives one panel and is in the file; the restarted test copy still shows one panel.
- [ ] Step C: Start with Windows and Pause. Autostart (Core, from the similar project: the Task Manager rule in its docs/research/startup-apps.md); the test copy's key `HKCU\Software\OmniTab-gui-test`; Pause disposes the hook and installs a new one at resume, the icon grey. Unit tests on a test key (StartupApproved 01 / 02 / none, a Run value for another exe). GUI test: Start with Windows in the test key. The owner: Pause gives Windows' Alt+Tab back at once; sign out and in.
