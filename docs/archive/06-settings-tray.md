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
- [x] Step B (done 2026-12-06): the settings in the menu.
  - Built: TrayMenu with two greyed headings, the display items and their ticks (set in the strip's Opening event; the active monitor's items greyed with Every monitor), a click = use + save + log. `SettingsFile` moved to Core (`Read`, `Save`; `Settings.ToJson` writes every key, indented). The GUI test's copy reads and saves `GuiTestContract.SettingsPath` (`%TEMP%\omnitab-gui\settings.json`); `SettingsMessage` still sets settings without saving.
  - The owner's choices (docs/decisions.md, 2026-12-06, step B): each save checks the file as it is then; a broken one goes to settings.broken.json, in place of an older one; a file that can't be read isn't replaced.
  - GUI test: deletes its copy's file before the start; the menu's "The active monitor only" is in the file and gives one panel; Exit, a second copy, still one panel; "Every monitor" saves the defaults.
  - Left (no case seen): a save fails if another program holds settings.json open without sharing delete at that moment (the review); the GUI test's own read shares delete.
  - For step C: add Start with Windows and Pause to `TrayMenuItem` and TrayMenu's Opening (the Run key's tick read there); the test copy's key from `GuiTestContract`, like `SettingsPath`.
- [x] Step C (done 2026-12-06): Start with Windows and Pause.
  - Built: `Autostart` in Core (the Run value OmniTab = the exe in quotes; an odd first byte in Task Manager's StartupApproved value = off; a click deletes that value; docs/research/startup-apps.md), unit tests in `HKCU\Software\OmniTab-tests\<guid>`. TrayMenu: Start with Windows and Pause OmniTab, both ticks. Pause disposes the hook, ignores commands (the test copy's too) and closes an open switcher; going on makes a new hook. Grey icon, tooltip "OmniTab (paused)".
  - The owner's choices (docs/decisions.md, 2026-12-06, the two step C entries): Pause is a tick; every click on an item, left or right, keeps the menu open (WinForms picks an item with the right button too).
  - GUI test: Start with Windows in `HKCU\Software\OmniTab-gui-test` (on; Task Manager's 01 is off; a click turns it on and deletes 01; off), Windows' own values the same before and after; paused, Alt+Tab shows nothing.
  - Review: a registry read error is logged instead of ending OmniTab. Left (no case seen): Pause while Tab is held after Alt+Tab; going on while Alt is held reinstalls the hook once.
  - The owner's test passed, sign-out and in included. For To do 7: the owner wants both the menu and the panels to look better.
