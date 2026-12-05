# OmniTab guide

## Settings

Until OmniTab gets its tray menu, its settings are in `%APPDATA%\OmniTab\settings.json`. Without the file, the switcher shows on every monitor.

To show it only on the monitor the mouse is on:

```json
{ "monitors": "active", "activeMonitor": "cursor" }
```

- `monitors`: `all` (every monitor) or `active` (one monitor).
- `activeMonitor`: which monitor is the active one: `cursor` (the monitor the mouse is on) or `foreground` (the monitor of the window in front; the mouse's when that's the desktop or the taskbar).

A key you leave out keeps its default. If the file can't be read, OmniTab uses the defaults and says why in its window.

After changing the file, type `reload` in OmniTab's window and press Enter. The next Alt+Tab uses the new settings.
