# To do 10: Switching to a minimized window is logged as FAILED (small)

Goal, in the user's words: "go with your suggestion" (To do 4 step B): a small to-do under Bugs me, so a switch to a minimized window is reported as it went and doesn't reach for AttachThreadInput.

## Problem / Goal
Switching to a minimized window works: it comes to the front and is restored. But OmniTab's console says it failed. In the GUI test (To do 4 step B, 10 runs), clicking minimized test window 4 logged "FAILED; in front: no window, restore from minimized started" in 9 runs and "worked only with AttachThreadInput" in 1, while the test saw the window in front and restored every time. Releasing Alt on a window that isn't minimized logged "worked after a harmless key press" in all 10 runs.

Cause (from the log, not yet confirmed in code): `WindowSwitcher.SwitchTo` starts the restore with ShowWindowAsync and checks the window in front right after SetForegroundWindow. While the restore runs, for a moment no window is in front, so the check says no and the next ways run: the harmless key, then AttachThreadInput, which is meant only as a last resort. "Failed" also skips the MRU update in `App.SwitchToSelected`, which then waits for Windows' event. The owner's copy has the same race.

## Read first
- src/OmniTab/WindowSwitcher.cs: `SwitchTo` and `IsInFront`.
- src/OmniTab/App.xaml.cs: `SwitchToSelected` (the log line; the MRU update only for the ways that worked).
- docs/research/gui-testing.md, "picking a window" (the 10 runs).
- docs/decisions.md 2026-12-01 "AttachThreadInput only as a fallback".
- src/GuiTest/Program.cs: `ClickMinimized` (the GUI test's minimized switch).

## Approach
- Only for a window whose restore was started: after SetForegroundWindow says yes, wait for it to be in front, checking every ~10 ms for up to ~200 ms, before trying the next way. A window that isn't minimized is checked once, as now, so normal switches stay at 2 to 4 ms.
- The panel is already hidden when the switch runs (`SwitchAndClose` hides it first), so the wait shows nothing; measure how long it really waits.

## Ask the user
- Should the GUI test check the test copy's log line for the click on the minimized window ("worked", not FAILED or AttachThreadInput)? Suggested: yes, the log is the only place that shows which way worked.
- The longest wait: suggested 200 ms.

## Test
- Claude: the GUI test, 10 runs: the minimized click logs a way that worked in every run, never FAILED, and no AttachThreadInput; the measured wait.
- User: minimize Notepad, Alt+Tab to it: the console line says it worked, not FAILED. A switch to a window that isn't minimized still feels instant.
