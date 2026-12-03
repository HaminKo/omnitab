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
