# OmniTab guide

## Settings

Right-click OmniTab's tray icon to choose:

- **Show the switcher on**: Every monitor, or The active monitor only.
- **Active monitor**, for The active monitor only: The mouse's monitor, or The front window's monitor (the mouse's when the desktop or the taskbar is in front). Greyed out while the switcher shows on every monitor.
- **Each monitor shows only its own windows**: each monitor's panel lists only the windows on that monitor.

A choice works from the next Alt+Tab on. OmniTab keeps it for its next start, in its [settings file](#the-settings-file).

With Each monitor shows only its own windows and a panel on every monitor, the selection is on the monitor the mouse is on. Move the mouse to another monitor while you hold Alt, and the selection moves to that monitor's panel; each monitor keeps its own selection until you let go. A monitor without windows says "No windows on this monitor", and letting go of Alt there does nothing. A quick Alt+Tab switches to the previous window on the mouse's monitor.

### The settings file

The menu saves the settings in `%APPDATA%\OmniTab\settings.json`:

```json
{
  "monitors": "active",
  "activeMonitor": "cursor",
  "onlyWindowsOnThisMonitor": false
}
```

- `monitors`: `all` (every monitor) or `active` (one monitor).
- `activeMonitor`: which monitor is the active one: `cursor` (the monitor the mouse is on) or `foreground` (the monitor of the window in front).
- `onlyWindowsOnThisMonitor`: `false` (every panel lists every window) or `true` (each monitor's panel lists only the windows on that monitor).

You can also edit it by hand: choose Exit in the tray icon's menu first, and start OmniTab again after. OmniTab reads the file only when it starts, and each click in its menu writes over it. A key you leave out keeps its default. If the file has a mistake, OmniTab uses the defaults and says why in its [log](#log); the next click in the menu keeps the broken file as `settings.broken.json` (in place of an older one) before it saves.

## Log

OmniTab writes what it does to `%LOCALAPPDATA%\OmniTab\omnitab.log`: each Alt+Tab with its window list, which way each switch worked, and problems such as a broken settings file. Each start moves the last log to `omnitab.old.log`, and so does a log that grows past 1 MB.

To watch it while you use OmniTab, in PowerShell:

```powershell
Get-Content "$env:LOCALAPPDATA\OmniTab\omnitab.log" -Wait -Tail 20
```

After OmniTab starts again or the log reaches 1 MB, run the command again: it keeps watching the moved file.
