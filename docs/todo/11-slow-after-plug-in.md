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
- [ ] Step A, the measurement: postponed (the owner couldn't plug a monitor in on 2026-12-08). The owner plugs a monitor in during normal use and Alt+Tabs at once, a few times, then starts the next chat. That chat reads the plug-in lines in the log itself (`$env:LOCALAPPDATA\OmniTab\omnitab.log`, and omnitab.old.log: each OmniTab start and each 1 MB moves the log there), writes the numbers into overlay.md, and plans step B from them.
- [ ] Step B: the fix, from step A's numbers. If making the panels is slow: make them at the display change, once the monitors are still. If Windows' own calls are slow: probably nothing to do; the finding goes into docs/research/overlay.md.
