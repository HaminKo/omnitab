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
- [x] Step B (2026-12-08): with the switcher closed, the monitors are read again 1 s after the last display or work-area change (`DisplayWatcher` also takes WM_SETTINGCHANGE / SPI_SETWORKAREA), and the panels made again if they differ; a reread that comes due while the switcher is open waits until it closes (from the review). Both changes and each reread are logged. The GUI test fakes both changes (the work-area one is sent, as Windows refuses to post it). Published as the owner's everyday copy.
  - The owner's test (a monitor disconnected and connected, probably a cable): after the disconnect the next Alt+Tab took 11 ms. After the connect, an Alt+Tab 1.2 s later still took about 2.35 s: the reread had made the panels before the taskbar appeared, the Alt+Tab waited for it and then made them all again for the taskbar's work-area change, slowly (1,331 ms for 4 panels). Numbers: docs/research/overlay.md, "Time to open after plugging in a monitor".
- [x] Step C (2026-12-08, tested 2026-12-09): a monitor with the same handle, place and scale keeps its panel (`MonitorInfo.IsSameScreen`, unit tested); only its work area may change, and the panel centres in the new one (`Overlay.KeepOn`). New monitors get a panel, gone ones' panels close, and the log names each panel kept, made or closed. A kept panel needs nothing more (WPF's source: a display change is handled only app-wide; Prepare and Reveal place it again in pixels). Owner's test (cable): the disconnect's reread 45 ms, the taskbar's work-area change 0 ms, but the Alt+Tab right after the connect still about 1.5 s (was 2.35 s): one new panel took 1,036 ms, the display change reached OmniTab late, and a switch blocked 1,479 ms. Left for To do 13 (Someday). Numbers: docs/research/overlay.md.
