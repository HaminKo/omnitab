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
- WPF windows aren't one window per control: check the automation ids and what posted messages can reach (untested).
- Screenshots: a separate command, saved to `$env:TEMP\omnitab-gui`. They show the user's open windows as thumbnails, so list only the test's own windows in this mode.
- Write docs/research/gui-testing.md (measured times and sizes), and add a wpf.md to the gui-test skill if it taught something new.

## Ask the user
- None open.

## Test
- Claude: the GUI test passes, and fails with a readable message when one control is broken on purpose; the checks.
- User: run it while working in another window; it never takes the focus or types.
