# OmniTab guide

## Settings

Until the tray menu gets its settings, they are in `%APPDATA%\OmniTab\settings.json`. Without the file, the switcher shows on every monitor.

To show it only on the monitor the mouse is on:

```json
{ "monitors": "active", "activeMonitor": "cursor" }
```

- `monitors`: `all` (every monitor) or `active` (one monitor).
- `activeMonitor`: which monitor is the active one: `cursor` (the monitor the mouse is on) or `foreground` (the monitor of the window in front; the mouse's when that's the desktop or the taskbar).
- `onlyWindowsOnThisMonitor`: `false` (every panel lists every window) or `true` (each monitor's panel lists only the windows on that monitor).

With `onlyWindowsOnThisMonitor` and a panel on every monitor, the selection is on the monitor the mouse is on. Move the mouse to another monitor while you hold Alt, and the selection moves to that monitor's panel; each monitor keeps its own selection until you let go. A monitor without windows says "No windows on this monitor", and letting go of Alt there does nothing. A quick Alt+Tab switches to the previous window on the mouse's monitor.

To show the switcher on every monitor, each with its own windows:

```json
{ "onlyWindowsOnThisMonitor": true }
```

A key you leave out keeps its default. If the file can't be read, OmniTab uses the defaults and says why in its [log](#log).

OmniTab reads the file when it starts. After changing it, choose Exit in the tray icon's menu and start OmniTab again.

## Log

OmniTab writes what it does to `%LOCALAPPDATA%\OmniTab\omnitab.log`: each Alt+Tab with its window list, which way each switch worked, and problems such as a broken settings file. Each start moves the last log to `omnitab.old.log`, and so does a log that grows past 1 MB.

To watch it while you use OmniTab, in PowerShell:

```powershell
Get-Content "$env:LOCALAPPDATA\OmniTab\omnitab.log" -Wait -Tail 20
```

After OmniTab starts again or the log reaches 1 MB, run the command again: it keeps watching the moved file.
