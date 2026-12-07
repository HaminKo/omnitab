# To do 12: A settings window (medium)

Goal, in the user's words: "I think I want a gui for the settings, not just right click options" (2026-12-06, after testing To do 6 step B).

## Problem / Goal
Since To do 6 the settings are in the tray icon's right-click menu: "Show the switcher on" (Every monitor / The active monitor only), "Active monitor" (The mouse's monitor / The front window's monitor), "Each monitor shows only its own windows", and from step C Start with Windows and Pause. The owner would like a window for them as well.

Not decided yet: what the menu lacks. Three reasons, each with its own fix:
- (a) The menu looks dated (WinForms draws it, not in Windows 11's style): restyling the menu, in To do 7 step A (the look), is cheaper than a window.
- (b) The options aren't clear from their names: a window with a short line under each setting.
- (c) More settings are coming: plan the window when they come, with them.

Claude's view (2026-12-06): with these few settings the menu does each in one click; a window means open, change, close. Submenus were rejected for two clicks per setting (docs/decisions.md, 2026-12-06, the tray menu).

## Read first
- docs/decisions.md: 2026-12-06 "The tray menu, Pause and Start with Windows" and "A menu click checks the settings file before it saves".
- src/OmniTab/TrayMenu.cs (the items and their Opening event), src/OmniTab/TrayIcon.cs (left-click does nothing yet), src/OmniTab/App.xaml.cs: `ChangeSettings`, `UseSettings`.
- docs/todo/07-polish-publish.md, step A (the look), for reason (a).

## Approach
- First the reason, with the owner. For (a) only: no window; restyle the menu in To do 7 and close this one.
- For (b) or (c): a WPF window, "OmniTab settings", opened by a "Settings..." item at the top of the menu and by a left-click on the icon; one window at a time (opening it again brings it to the front). Radio buttons for the display mode and the active monitor (greyed with Every monitor), a check box for the window filter and for Start with Windows, a short line under each. A change applies and saves at once through `ChangeSettings`, as the menu does, so no OK or Cancel. The menu keeps its one-click items.
- Its look: WPF's Fluent theme (`ThemeMode`, from .NET 9) may give Windows 11's style and its light and dark mode (untested). Per-monitor DPI as the panels have it.

## Ask the user
- Which reason: (a), (b) or (c)? Suggested: (b), a window with a line of explanation under each setting.
- Apply at once, or OK and Cancel? Suggested: at once, as the menu does.
- Does the menu keep its settings items? Suggested: yes, with "Settings..." above them.
- Does a left-click on the tray icon open the window? Suggested: yes. **Changed 2026-12-06:** no: a left-click opens the menu (the owner, docs/decisions.md); the window opens from the menu's "Settings..." item.

## Test
- Claude: unit tests for any new logic in Core; the GUI test opens the window with the menu message, changes a setting through UI Automation (without moving the mouse; whether the window takes the front is for the build session), and checks the file and the next Alt+Tab; a screenshot of the window.
- User: open it from the menu and by left-click; change each setting and see the menu's ticks follow; close it with Esc and the close button.
