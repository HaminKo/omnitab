# To do 11: The first Alt+Tab after plugging in a monitor is slow (small)

Goal, in the user's words: "someday is fine" (To do 5 step D): find out why the first Alt+Tab after plugging in a monitor takes seconds, and make it quick if OmniTab is the cause.

## Problem / Goal
On 2026-12-06, testing To do 5 step D, the owner plugged a monitor back in and pressed Alt+Tab. OmniTab's console line "read, thumbnails made and panels laid out" said 2,329 ms; one second later the next Alt+Tab took 537 ms. Both made the panels again for 4 monitors, so the monitors still changed between the two. Measured the same day: 19 to 22 ms for a normal Alt+Tab, 111 ms for the Alt+Tab that made the panels again after unplugging (4 to 3 monitors). Only the first one or two Alt+Tabs after a change are slow; the switch still works, the keys wait their turn.

Not known: which part takes the time. That console line lumps reading the windows, the MRU order, reading the monitors, making the panels again (`Overlays.MakeFor`) and Prepare (thumbnails and layouts). Guess, not measured: Windows was still setting up the new monitor, and one of these calls waited for it.

## Read first
- docs/research/overlay.md: "Time to open after plugging in a monitor", "Time to open on three monitors", "One panel per monitor".
- src/OmniTab/App.xaml.cs: `Open` (the timing and the console line).
- src/OmniTab/Overlays.cs: `ReadMonitors`, `MakeFor`, `Prepare`.
- src/OmniTab/Overlay.cs: the constructor (a new panel is made at (0, 0) and moved to its monitor).

## Approach
- Step 1, measuring only: split the console line's time into its parts (windows read, monitors read, panels made again, Prepare), then the owner plugs a monitor in and Alt+Tabs right away, a few times.
- Then, by what the numbers say. If making the panels is the slow part: make them again at the display change itself (DisplayWatcher, after the monitors are still) instead of at the next Alt+Tab. If it's Windows (reading windows or thumbnails while it reconfigures): probably nothing to do.

## Ask the user
- Keep the split times in the console for good, or only while measuring? Suggested: only while measuring; To do 6 removes the console anyway.

## Test
- Claude: the GUI test (unchanged behaviour); the split times print.
- User: plug a monitor in, Alt+Tab at once, three times; send the console lines.

## Progress
Answers (owner, 2026-12-08): the split times stay in the log for good (the console became the log in To do 6, capped at about 2 MB); the owner measures with this build published as the everyday copy, so any plug-in during the day is caught.
- [x] Step A, the code (2026-12-08): measuring only. The Alt+Tab line splits its time (waiting for the app's thread, windows read, monitors read, thumbnails and layout) and has ms in its clock; each display change is logged with its time, also with the switcher closed; panels made again say how long making the new ones and closing the old ones took, and which monitors differed; the "shown" line splits icons and drawing. The GUI test checks that these lines print. How to read the lines and a normal Alt+Tab's baseline: docs/research/overlay.md, "Time to open after plugging in a monitor". Published as the owner's everyday copy.
- [x] Step A, the measurement (2026-12-08): a software stand-in, not a cable: the owner disconnected and reconnected a monitor in Windows' Display settings, twice. The first Alt+Tab after each reconnect took 204 and 240 ms, nearly all of it making the 4 panels again (180 to 230 ms), although only Windows' monitor handles had changed; Windows' own calls took their normal time. The 2,329 ms of 2026-12-06 didn't come back (those Alt+Tabs came 3 and 13 s after the reconnect); a real cable plug-in is still unmeasured, and the logging stays. Numbers: docs/research/overlay.md, "Time to open after plugging in a monitor".
- [ ] Step B: make the panels again before the next Alt+Tab (about 60 lines; Sonnet will do). Decided 2026-12-08, docs/decisions.md.
  - `DisplayWatcher` also reports a work-area change: WM_SETTINGCHANGE with wParam SPI_SETWORKAREA (0x002F), as when the taskbar appears on a monitor just connected. It's logged with its time, like a display change.
  - `App`: a 1 s DispatcherTimer, started again at every display or work-area change, open switcher or not. Its tick, only with the switcher closed: `_overlays.ReadMonitors()`, which makes the panels again only if the monitors differ (`MakeFor` logs it as now); plus one line with its time saying the monitors were read again after the change, and whether the panels were made again. With the switcher open, nothing changes: a display change hides it and `Reopen` shows it 300 ms later; a work-area change while it's open is left, as before.
  - An Alt+Tab within that 1 s makes the panels itself, as today.
  - GUI test: with the switcher closed, post WM_DISPLAYCHANGE, and in another check WM_SETTINGCHANGE / SPI_SETWORKAREA, to the test copy's display watcher (`TestedApp`, as the existing display-change step does); within about 2 s the log has the "read again" line, with the panels not made again (the monitors didn't change).
  - Docs: overlay.md, "One panel per monitor" (made again 1 s after a change too); CLAUDE.md Decisions, one line next to the display change's.
  - Owner's test: disconnect and reconnect a monitor in Display settings as in step A, wait 2 s, Alt+Tab: the log shows the panels made again before it, and the Alt+Tab at normal speed (10 to 25 ms). Later, any real cable plug-in: send nothing, the next chat reads the log.
