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
- [ ] Step B: picking. Alt release and a click on a tile switch to the test's window; a minimized one is restored; the next opening has it first and starts at the second tile; the front is given back after each switch. The click as posted mouse messages to the panel; a "click tile N" message if WPF ignores those. The test copy's panel ignores the real mouse if posted clicks still reach it then: in step A a real click on it (the owner's) picked a test window and failed the test.
- [ ] Step C: screenshots. `-- screenshots`: the switcher with the test's windows over a plain backdrop of the test's, saved to `$env:TEMP\omnitab-gui`; Build specifics; wpf.md in the gui-test skill. The test's windows go on the primary monitor behind the backdrop here: off-screen windows aren't painted, their thumbnails show a white inside (step A, docs/research/gui-testing.md).
