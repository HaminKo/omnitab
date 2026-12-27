# OmniTab guide

## Keys

Alt+Tab opens the switcher with every window, the previous one selected; Alt+Shift+Tab with the last one selected. Alt+` (the key left of 1) and Alt+Shift+` open it with [each monitor's own windows](#each-monitors-own-windows). You can change both keys, or turn one off, in the [settings window](#settings). While the switcher shows:

- Tab or Right selects the next window, Shift+Tab or Left the one before; Up and Down move by row. ` and Shift+` move as Tab does.
- Let go of Alt, press Enter, or click a window to switch to it. Esc closes the switcher without switching.
- Type to narrow the windows ([searching by typing](#searching-by-typing)); Delete closes the selected window ([closing windows](#closing-windows)).

Ctrl+Alt+Tab still opens Windows' own switcher. The switcher lists only the windows on the virtual desktop you're on.

## Settings

Click OmniTab's tray icon (left or right) to choose:

- **Show the switcher on**: Every monitor, or The active monitor only.
- **Active monitor**, for The active monitor only: The mouse's monitor, or The front window's monitor (the mouse's when the window in front has no tile, such as the desktop or the taskbar). Greyed out while the switcher shows on every monitor.
- **Look**, a submenu:
  - **Background**: See-through (what's behind shows faintly), Blurred (Windows' frosted glass, as in Windows' own menus and flyouts), or Solid. With Windows' transparency effects turned off, Blurred looks solid.
  - **Colours**: Follow Windows (light or dark as Windows' mode, in Settings > Personalization > Colors > Choose your default Windows mode), Dark, or Light. The menu and the settings window take these colours too.

The menu stays open after each choice, so you can change several at once. Press Esc or click elsewhere to close it.

**Settings...**, at the top of the menu, opens OmniTab's settings window: the same settings, Start with Windows and the two hotkeys, each with a short line saying what it does. The **Hotkeys** are only there: pick the key for all windows and the key for each monitor's own windows from a list of keys that don't type into the search (Tab, the key left of 1, and ten punctuation keys), or Off. Choosing the key the other hotkey has swaps the two, so they are never the same. Off for all windows gives Alt+Tab back to Windows. A choice there works at once, as in the menu, and the menu shows it too. Press Esc or click its close button to close it. Pause OmniTab and Exit are only in the menu.

A choice works from the next Alt+Tab on. OmniTab keeps it for its next start, in its [settings file](#the-settings-file).

### Each monitor's own windows

Alt+` opens the switcher with each monitor's panel listing only the windows on that monitor. With a panel on every monitor, the selection is on the monitor the mouse is on. Move the mouse to another monitor while you hold Alt, and the selection moves to that monitor's panel; each monitor keeps its own selection until you let go. A monitor without windows says "No windows on this monitor", and letting go of Alt there does nothing. A quick Alt+` switches to the previous window on the mouse's monitor.

### Start with Windows

**Start with Windows** in the menu starts OmniTab each time you sign in. It starts the copy you ticked it in, from that folder, so tick it in a copy that stays where it is. If you turn OmniTab off in Task Manager's Startup apps (or Settings > Apps > Startup), the tick goes off too; ticking it again turns it back on there as well.

### Pause

**Pause OmniTab** gives Alt+Tab back to Windows at once: the icon turns grey, and Alt+Tab shows Windows' own switcher. Click it again to get OmniTab's switcher back. A pause lasts until you click it again or choose Exit; OmniTab always starts unpaused.

### The settings file

The menu and the settings window save the settings in `%APPDATA%\OmniTab\settings.json`. With the defaults, it holds:

```json
{
  "monitors": "all",
  "activeMonitor": "cursor",
  "allWindowsKey": "tab",
  "ownWindowsKey": "backtick",
  "background": "seeThrough",
  "colours": "followWindows"
}
```

- `monitors`: `all` (every monitor) or `active` (one monitor).
- `activeMonitor`: which monitor is the active one: `cursor` (the monitor the mouse is on) or `foreground` (the monitor of the window in front).
- `allWindowsKey`: the key that opens the switcher with every window, with Alt held. `ownWindowsKey`: the key that opens it with [each monitor's own windows](#each-monitors-own-windows). Each one of `tab`, `backtick` (the key left of 1 on a US layout), `minus`, `equal`, `leftBracket`, `rightBracket`, `semicolon`, `quote`, `comma`, `period`, `slash`, `backslash` (named for the US layout), or `none` to turn it off. With `allWindowsKey` off, Alt+Tab shows Windows' own switcher. The two can't be the same key; in the settings window, choosing the other's key swaps them, and in the file you set both. An older file with `"onlyWindowsOnThisMonitor": true` starts with the two keys swapped.
- `background`: `seeThrough`, `blurred` or `solid`.
- `colours`: `followWindows`, `dark` or `light`.

You can also edit it by hand: choose Exit in the tray icon's menu first, and start OmniTab again after. OmniTab reads the file only when it starts, and each change in its menu or settings window writes over it. A key you leave out keeps its default. One mistake anywhere in the file, such as a misspelt key or value or a missing comma, makes OmniTab use the defaults for every setting, and its [log](#log) says why. The next time you change one of these settings, OmniTab keeps the broken file as `settings.broken.json` (in place of an older one) before it saves.

## Searching by typing

While the switcher shows, type part of a window's title or of its program's name, such as "note" for Notepad or a document called "Meeting notes", or "steam" for every Steam window, also its "Friends List". Only the windows whose title or program holds the text stay, in the same order; upper and lower case don't matter. A line at the top of each panel shows what you typed ("Search: note"); a long text shows only its end. The first match is selected, or the second when the first is the window you're in.

A program is found by the name in its file's details, such as "Google Chrome" or "Visual Studio Code", and by its file name, such as "chrome" or "code". A Store app, such as Calculator, is found by its name in the Start menu. The [log](#log) shows the names after each window in an Alt+Tab's list.

Once you have typed a letter, the switcher stays open when you let go of Alt, so you can type with both hands. Tab and the arrow keys move among the matches, with or without Alt. Press Enter or click a window to switch to it. Press Esc to close the switcher without switching, or click outside the panels: what you click comes to the front, and the switcher closes.

- Backspace takes back the last letter; with nothing left, every window shows again, and the switcher stays open.
- Letters, digits and Space type. They are read from the keys, so typing works the same with a Korean keyboard layout, but a title in Hangul can't be found this way.
- Opened with Alt+`, each monitor searches its own windows.
- A panel without a match says "No windows match"; Enter there closes the switcher without switching.
- Clicking the window you were in doesn't close the switcher, as that window is still in front: press Esc. The Windows key opens Start and closes the switcher.
- The next Alt+Tab starts without a search. Delete still closes the selected window while you search.
- Enter also switches in a plain Alt+Tab, while you hold Alt.

## Closing windows

While the switcher shows, press Delete to close the selected window, the way its title bar's X does. The switcher stays open: the window's tile goes once the window has closed, and the next tile takes its place, selected. Letting go of Alt (if you haven't typed a search) or Enter then switches as usual.

With the mouse, point at a tile: an X shows at the right end of its title (a very narrow tile has none). Click the X to close that window; a click elsewhere on the tile still switches to it. The selection stays where it was. After a window closes, the X of the tile that slid under the mouse shows at once, so you can click again to close the next one. A double-click closes only one window.

- A program can still ask first, for example "Save changes?". Its tile stays until it has closed, and the question waits in that window, so nothing is lost. If the question comes to the front while you search, the switcher closes so you can answer it.
- A dialog's tile, such as Notepad's "Save as", closes only the dialog. Its main window then takes the tile, and a second Delete or click closes that.
- Holding Delete closes one window; press it again for the next. Delete right after Alt+Tab, before the switcher shows, closes nothing.
- A window of a program running as administrator can't be closed from OmniTab: Windows doesn't allow it. Its tile stays, and the [log](#log) says why.

## Log

OmniTab writes what it does to `%LOCALAPPDATA%\OmniTab\omnitab.log`: at each start, where it runs from, the git commit its code is based on, and the panels it made, one per monitor, plus a hidden spare for a monitor plugged in later; each Alt+Tab with its window list and how long each part of opening and showing took; each switch with its time, which way worked and how long each of its steps took; each key typed to search, with the search text so far and how many windows match; the key press OmniTab sends at an Alt+Tab, when it was slow or may have come after Alt's release; when it let go of a key that Windows would have kept as held down, without the key's name; each display change (a monitor plugged in or out) or work-area change (the taskbar moved or appeared), which panels were kept, made or closed after one (and when a new spare was made), and problems such as a broken settings file. Each start moves the last log to `omnitab.old.log`, and so does a log that grows past 1 MB. The log holds your windows' titles, so read it before you share it.

To watch it while you use OmniTab, in PowerShell:

```powershell
Get-Content "$env:LOCALAPPDATA\OmniTab\omnitab.log" -Wait -Tail 20
```

After OmniTab starts again or the log reaches 1 MB, the command keeps watching the old, moved file: run it again to watch the new one.
