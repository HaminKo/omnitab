# To do 4: GUI test and screenshots (medium)

Goal: a test that drives the real app and checks what it shows, and screenshots Claude reads, before the overlays multiply in To do 5.

## Problem / Goal
Unit tests don't see the screen. A test opens the overlay, moves the selection, picks and cancels, and checks the result.

## Read first
- The gui-test skill, "Setting it up" and its winforms.md (the nearest worked example; WPF has no file there yet).
- The similar .NET project named in docs/local.md: src/GuiTest.

## Approach
- `src/GuiTest`, a console program; no extra NuGet package. UI Automation reads the overlay; messages posted to OmniTab's own hidden window stand in for the keys (open, next, previous, up, down, pick, cancel). A click on a tile (`Overlay.TileClicked`, To do 3 step D) needs its own way in.
- The app's `--gui-test`: no keyboard hook, its own single-instance lock, so it runs beside the user's copy. `--settings PATH` points to the temp folder.
- The test opens its own windows as switch targets and never switches to the user's.
- WPF windows aren't one window per control: check the automation ids and what posted messages can reach. Found in step A: the titles' TextBlocks carry the ids (Border and Canvas have no automation peer, thumbnails aren't in the tree); the commands go to a message-only window of the app's. Posted mouse messages to the panel: step B.
- Screenshots: a separate command, saved to `$env:TEMP\omnitab-gui`. They show the user's open windows as thumbnails, so list only the test's own windows in this mode.
- Write docs/research/gui-testing.md (measured times and sizes), and add a wpf.md to the gui-test skill if it taught something new.

## Ask the user
- None open. Answered 2026-12-03 (owner: "go with your suggestions"):
  - The test copy lists only the test's own windows, in the GUI test and the screenshots (`--gui-test PID`).
  - The test's windows are off-screen; in a corner of the primary monitor if their thumbnails stay empty there.
  - Picking a window brings the test's own window to the front (that is what's tested); the test gives the front back after each switch. OmniTab's harmless key (0xE8) may be pressed, as in real use.
  - `--settings PATH` comes with To do 6 (no settings file yet).

## Test
- Claude: the GUI test passes, and fails with a readable message when one control is broken on purpose; the checks.
- User: run it while working in another window; nothing is typed into your windows, and your window is back in front after each switch (the focus never moves in step A, which doesn't switch).

## Progress
- [x] Step A (done 2026-12-03): test mode and the first checks. App, under `--gui-test PID`: its own lock, no hook, no console commands, only that process's windows listed, and it quits when that process ends. A message-only window "OmniTab GUI test": a posted `WM_APP + 1` with a `SwitchCommand` as wParam runs it through `OnCommand`. The tiles' titles carry automation ids `Tile1`... and the selected one ItemStatus "selected" (`GuiTestContract` in GuiTestWindow.cs, shared with the test). New src/GuiTest (TestedApp starts and reads the copy, TestWindows, Checks): 5 wide windows of its own off-screen (one with an owned dialog); 28 checks: the panel centred on the primary monitor, one tile per window, Tab, Shift+Tab, Up, Down, Alt+Shift+Tab, Esc, and the user's window keeps the front. Shown to fail with Up wired as Down. The owner's run passed beside their OmniTab with `--no-build`; a build needs their copy closed, even without a code change (docs/research/gui-testing.md).
- [x] Step B (done 2026-12-03): picking. The GUI test switches by Alt release (test window 2) and by a click (minimized test window 4, restored), checks the next opening has the switched-to window first and starts on tile 2, and gives the front back to the window in front before each switch; 52 checks, ~3.2 s. Posted mouse messages reach WPF only depending on the real cursor (2 of 4 probe runs wrong), so the test clicks with `WM_APP + 2` (tile's place as wParam) to the command window, which calls `Overlay.ClickTile`; the test copy's panel ignores the mouse (`IgnoresMouse`). Not in the GUI test: the tile under the mouse and press/release pairing (hand test). Found: a switch to a minimized window logs FAILED although it works: To do 10.
- [x] Step C (done 2026-12-03): screenshots. `dotnet run --project src/GuiTest -- screenshots [switcher | minimized]`: a light backdrop with rows of text (Backdrop.cs, topmost tool window that never takes the front) over the primary monitor's work area, the test's windows stacked behind it, and each screen saved as the panel plus 16 px to `$env:TEMP\omnitab-gui` (Screenshots.cs; 1640 x 1220 px, ~2.5 s for both). `switcher`: just opened, tile 1 selected; `minimized`: test window 4 minimized and selected. CopyFromScreen includes DWM thumbnails, and covered windows are painted. It saves only when the panel lies over the backdrop (for To do 5's panels on other monitors). Owner: the backdrop may cover the primary monitor for ~3 s. Build specifics and wpf.md in the gui-test skill written. Found: GUI test front checks fail when another window takes the front during a run (rerun).
