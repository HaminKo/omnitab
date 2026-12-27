# OmniTab

## Goal
A Windows 11 Alt+Tab replacement that can show the window switcher on all monitors at the same time, with a setting to show it only on the active monitor instead. One user for now (the owner). The full spec, with the agreed changes marked: docs/spec.md.

Don't build issues labelled `someday` until asked.

## User and environment
- Windows 11 (build 26300), several monitors with different scaling, one at negative coordinates.
- C# on .NET 10 (LTS) with WPF; SDK 10.0.404.
- Shell: PowerShell 5.1 in the VS Code terminal. `dotnet`, `git` and `gh` are on PATH.
- Real paths: docs/local.md (gitignored).

## Working style
- Tracker: GitHub issues in this repo, board "OmniTab" (user project 7), release milestone "Public release" (made with its first item); rules in docs/tracker.md. #N = To do N from 3 on; To do 1 and 2 are only in docs/archive (#1 and #2 are old test issues).
- One issue per chat, built with the /build-issue skill (`/build-issue N`, or `/build-issue N, step B` for one step of a bigger issue); new issues are written with /add-issue.
- Commit after each working step; end a step with the finish-step skill.

## Build specifics
- Checks, run from the project folder (times measured 2026-12-01, skeleton only):
  - Fast, after edits: `dotnet build` (1.5 s; warnings are errors, except NuGet's security warnings). While the owner's OmniTab runs from src/OmniTab/bin it fails (file locked): build into a scratch folder instead, `dotnet build src/GuiTest/GuiTest.csproj -p:OutDir=<scratch folder>\` (trailing backslash; builds OmniTab.exe too; the GUI test runs from there).
  - Once per step, each its own call: `dotnet test` (2 s); `dotnet format --verify-no-changes` (5.5 s).
  - On GitHub: each push runs `dotnet build`, `dotnet test` and `dotnet format --verify-no-changes` on a fresh Windows computer (.github/workflows/checks.yml; not the GUI test). Read it with `gh run list` (docs/research/build-setup.md, "GitHub checks").
  - Once per step that changes the app or the GUI test, its own call: the GUI test, `dotnet run --project src/GuiTest` (11 to 18 s plus its build on 4 monitors, measured 2026-12-06; 20.5 s on 2026-12-07; 18 s on 2026-12-09; 19 s on 2026-12-10; 23 s plus its build after To do 12; 26 s with `--no-build` after To do 14 step B; 26 to 29 s after step C; 32 s after To do 15; 45 s after To do 16 step A, on 3 monitors; 33 s after step B with `--no-build`; exit 0). It runs beside the owner's OmniTab, but no build can while that one runs from src/OmniTab/bin, even without a code change (it locks the folder; docs/research/gui-testing.md): ask the owner to close it, run an already built test with `--no-build`, or build the GUI test into another folder (`-p:OutDir=`) and run its GuiTest.exe there. Its panels show ~3 s in the middle of every monitor (a real click there picks nothing), and two of its own windows take the front for a moment each before the test gives it back. It needs a window in front at its start (else it stops and says so). A check about the front (the switches' log lines too) can fail when another window takes or drops the front during the run (the owner working), and an Up/Down or window filter check when the mouse moves to another monitor: run it again. A UI change gets a step in it (src/GuiTest/Program.cs), in the same build step.
  - Screenshots, when a step changes the look: `dotnet run --project src/GuiTest -- screenshots` (all thirteen; eight took 6.6 s, measured 2026-12-06; not at the same time as the GUI test), or by name: `scale` (the panel on a monitor at another scale than the primary's, skipped without one), `switcher` or `minimized` (the primary's), `hover` (the primary's with tile 2's X under the mouse), `empty` (the window filter's "No windows on this monitor" panel on the first monitor that isn't the primary, skipped with one), `search` and `search-none` (the primary's after typing "window 2" and "window x": the search line over one tile, and over "No windows match"), `light` and `blurred` (the primary's, in light colours, and blurred in dark), `menu` and `menu-light` (the tray menu with its Look submenu, dark and light, about 750 x 830 px), `settings` and `settings-light` (the settings window, dark, and light after a change while open, about 840 x 1200 px). Saved to `$env:TEMP\omnitab-gui` as PNGs, up to 1640 x 1220 px, about 2,700 tokens each (estimate). A backdrop covers the primary monitor meanwhile, and for `scale` and `empty` their monitors too. Read only the ones the change affects.
- Run: `dotnet run --project src/OmniTab` (waits until Exit in the tray icon's menu). Its log: `$env:LOCALAPPDATA\OmniTab\omnitab.log`.
- Publish: `dotnet publish src/OmniTab -p:PublishProfile=win-x64` makes `publish\OmniTab.exe` (69.5 MB, 2 to 7 s, measured 2026-12-06), where the owner's everyday copy runs: it fails while that copy runs (ask the owner to Exit it). A published exe in the GUI test: docs/research/build-setup.md.
- Release steps: docs/release.md, "Making a release".
- Worktree specifics: a new worktree needs only `dotnet build` (docs/local.md is copied by the worktree script); nothing else is copied or linked.
- Icons: `powershell -NoProfile -ExecutionPolicy Bypass -File tools/make-icons.ps1` redraws src/OmniTab/OmniTab.ico and OmniTab-paused.ico; change the script, never the files by hand.
- Docs to update when behaviour changes: README.md (headline features, install, uninstall and run steps, Credits) and any docs/ pages it links to; when the panels' look changes, copy a new `switcher` screenshot to docs/images/switcher.png (the README's close-up; docs/images/desktop.png, the owner's own picture of every monitor, isn't redrawn); docs/spec.md when the owner changes the spec (mark the change with its date).
- Must keep working: nothing yet. From To do 2 on, always: with OmniTab closed, crashed or paused, Windows' own Alt+Tab works, and the Alt key is never left stuck down.
- Review checklist: docs/review.md (OmniTab's own rules: the hook, the front, threads, the GUI test, the user's files).

## Status
Now and next: the In progress and Todo cards on the board (docs/tracker.md).

## Decisions
Reasons, who decided and what was rejected: docs/decisions.md.
- Own program, not DisplayFusion or a fork of an existing switcher.
- .NET 10, not .NET 8 (out of support since 2026-11-10).
- NuGet packages come only from nuget.org, through the repo's nuget.config.
- The app manifest sets PerMonitorV2; WinForms' warning about it (WFO0003) is off in the app project only.
- WPF, also for the tray menu (its own Windows 11 style, TrayMenu.xaml, colours following the Look submenu); WinForms only for the tray icon; MSTest is the only NuGet package (tests only), so P/Invoke is written by hand.
- The hook never swallows Alt; every other key goes one way from its press to its release, but the release of a key Windows reports as down is passed on, and a press over 2 s after a key's last event is a new one (not for a swallowed Delete while switching). OmniTab notices when Windows removed the hook and reinstalls it.
- The hook's callback never sends input: its harmless key press at an Alt+Tab goes from the thread pool.
- A removed hook is noticed by Alt being down without the hook having seen it; no reinstall on a timer.
- Alt+Tab opens OmniTab's switcher only on an Alt press its hook saw; otherwise it stays Windows'. The same goes for the second hotkey.
- Two hotkeys, Alt plus a key from a short list (Tab ` - = [ ] ; ' , . / \ or none): all windows (Alt+Tab) and each monitor's own (Alt+`); they replace the window filter setting.
- While switching, the hook swallows every key except Alt, Shift, Ctrl and the Windows keys; the last Alt key's release, Enter, Esc or a click on a tile ends it; a display change only hides the switcher for 300 ms.
- With the switcher closed, the panels are brought up to date 1 s after the last display or work-area change, if the monitors differ; a monitor with the same handle, place and scale keeps its panel.
- A spare hidden panel ("OmniTab spare panel") goes to a monitor plugged in, and a new one is made 10 s after the last display or work-area change; an open switcher stays open through a display change that leaves its monitors as they are.
- The display watcher stays on the app's thread (its changes come in order with posted commands); the log times each part of making a panel and of a switch.
- One tile per group of owned windows: the window of the group used last. Windows on other virtual desktops are left out.
- AttachThreadInput is only a fallback for switching windows.
- Delete closes the selected window with a posted SC_CLOSE (one per press, never with Ctrl, not before the panels show); its tile goes once the window is gone, and the selection keeps its place.
- The X on the tile under the mouse closes its window as Delete does; a double-click closes one window; a tile too narrow for it has none.
- A switch waits once, up to 200 ms, after Windows' first yes for its window; with no window in front then, it ends without the harmless key or AttachThreadInput (the program takes the front later).
- Look: 90 % see-through by default, colours following Windows' mode, on a normal window with an extended DWM frame (not AllowsTransparency); blurred (Windows' acrylic, sent WM_NCACTIVATE before it shows), solid and light colours are settings in the menu's Look submenu.
- A tray program without a console; what the console showed goes to %LOCALAPPDATA%\OmniTab\omnitab.log, written on the app's thread, never the hook's.
- Up and Down move by row in the switcher's grid.
- Typing while switching narrows the tiles to titles or program names (description, file name, a Store app's name) holding the text. Once typed, the switcher stays open after Alt's release; Enter, Esc and another window coming to the front end it inside the hook's rules (the front reported to the hook's own thread), a click on a tile in the app.
- "Run as administrator" startup is for later (issue #17), and only for a copy in Program Files.
- The window filter, MRU order and selection are plain code without Win32 calls, so they can be unit-tested.
- The GUI test drives OmniTab with posted messages, never real keystrokes or clicks; a click is a message to the test copy, whose panel ignores the mouse. The real Alt+Tab is on the user's test checklist.
- The GUI test's copy (`--gui-test PID`) lists only the test's own windows.
- Screenshots: the test's windows on the primary monitor behind a backdrop of the test's; a picture only of a panel over a backdrop.
- Display modes: chosen in the tray menu, saved at each click in %APPDATA%\OmniTab\settings.json (a broken file kept as settings.broken.json), read at start. The GUI test's copy has the menu without a tray icon, and never reads or writes the owner's settings file or Run key.
- A settings window, from the menu's "Settings...": the menu's settings with a line on each, applied at once; the menu keeps every item but the hotkeys; Pause and Exit only in the menu.
- A left or right click on the tray icon opens the menu. It stays open after a click on an item (left or right); Esc, a click elsewhere or Exit closes it.
- With the window filter (Alt+`): the selection follows the mouse's monitor, and each monitor keeps its own selection.
- Panels stay normal always-on-top windows (no UI Access); the owner's notification popups step under them by the title "OmniTab switcher", so keep that title.
- Pause removes the hook and ignores switcher commands until it's clicked again.
- Start with Windows' tick also reads Task Manager's StartupApproved value (odd first byte = off), and a click deletes that value.
- Publish: a self-contained single-file exe, compressed, run every day from publish\. Version numbers (Semantic Versioning) from 0.1.0, only in Directory.Build.props; a release ships OmniTab.exe and THIRD-PARTY-NOTICES.txt.
- OmniTab's icon: three white tiles on blue (grey while paused), one drawing for the exe and the tray.
- Public repo from the first release (0.1.0); the old private one, with the history before a picture was blurred, is kept as an archive.
- MIT license, copyright "the OmniTab authors" (no personal name or login).
- GitHub runs build, unit tests and format on every push, never the GUI test; global.json keeps every build on a .NET 10 SDK.

## Project docs
- README.md: the GitHub page. docs/images/: its pictures.
- CHANGELOG.md: what each version gives users; a change users can see adds a line under Unreleased.
- docs/release.md: how a release is made.
- docs/guide.md: for users: the settings in the tray menu and the settings file, the log.
- docs/spec.md: the owner's full spec with agreed changes.
- docs/local.md: this PC's paths and copy-ready commands (gitignored).
- docs/tracker.md: rules for the issues. docs/archive/: to-do files from before 2026-12-23 (read only when an issue or doc names one).
- docs/decisions.md: decisions with reasons, newest first.
- docs/review.md: the review checklist.
- docs/research/: one file per topic. prior-art.md: similar tools and what they do. build-setup.md: .NET build settings, DPI manifest, NuGet, publishing, icons. gui-testing.md: the GUI test, what works and its times. startup-apps.md: the Run key and Task Manager's Startup apps. docs-review.md: the docs checked against the code before the first release, and what was decided on each finding.

## Never in tracked files
- Personal paths (the user folder, drive paths): they go in docs/local.md.
- The GitHub login used for pushes: it goes in docs/local.md; current files only, old commits that hold it are fine.
- Names of the owner's other projects and accounts: docs/local.md. (The owner's own name is fine in this repo.)
