# To do 13: The first Alt+Tab right after plugging in a monitor still takes about 1.5 s (medium)

Goal: the rest of To do 11 (whose goal, in the owner's words: "someday is fine"; this to-do agreed 2026-12-09 with "go with your suggestions"): find out what still takes about 1.5 s in the first Alt+Tab right after a monitor is connected, and make it quick if OmniTab can.

## Problem / Goal
To do 11 (archived: docs/archive/11-slow-after-plug-in.md) brought the first Alt+Tab after a cable connect down from about 2.35 s to about 1.5 s from the key press, and made a disconnect and the taskbar's work-area change nearly free. In the owner's test on 2026-12-09 (left monitor disconnected and connected, Alt+Tab at once), three things were still slow, all measured from the log:
- Making the new monitor's one panel took 1,036 ms, about what all four took on 2026-12-08 (452 and 1,331 ms). So right after a connect, making panels is slow once, not per panel. Why: not known; guess, Windows still setting up the monitor.
- WM_DISPLAYCHANGE reached OmniTab about 2.8 s after an Alt+Tab had already read the new monitor, so the 1 s reread (To do 11 step B) couldn't make the panel before the Alt+Tab. When Windows sent it isn't known: OmniTab's thread was busy.
- The switch at that Alt+Tab, to a minimized Chrome window, took 1,479 ms ("worked only with AttachThreadInput"; normally about 20 ms), on OmniTab's thread. Two Alt+Tabs pressed meanwhile waited 2,268 and 698 ms; the second switched to nothing (FAILED, the other Chrome window in front).

Seen once each (one test). Already ruled out: making every panel again (To do 11 step C keeps the unchanged monitors' panels); the 1 s reread for the disconnect and the taskbar (both work). Everything still works, only late.

## Read first
- docs/research/overlay.md: "Time to open after plugging in a monitor", the entry measured 2026-12-09.
- src/OmniTab/Overlays.cs: `UseMonitors`, `Make`. src/OmniTab/Overlay.cs: the constructor (window made, DWM attributes, moved to its monitor with `Place`).
- src/OmniTab/App.xaml.cs: `Open`, `OnDisplayChanged`, `ReadMonitorsAgain`. src/OmniTab/DisplayWatcher.cs.
- src/OmniTab/WindowSwitcher.cs: `SwitchTo`, `SwitchWithAttachedInput`.

## Approach
- Step 1, measuring only: log which part of making a panel takes the time (the WPF window and its handle, the DWM attributes, the move to its monitor) and which call of a slow switch (SetForegroundWindow, the harmless key press, AttachThreadInput, the restore wait). The owner connects a monitor and Alt+Tabs at once, a few times.
- Then, by the numbers. Ideas, none checked: show the switcher on the kept monitors at once and make the new monitor's panel after it (it joins at the next Alt+Tab); notice a new monitor earlier than WM_DISPLAYCHANGE; keep a slow switch from holding up the next Alt+Tab. If it's Windows' own calls waiting on the new monitor: probably nothing to do.

## Ask the user
- Worth building at all? Suggested: only if it bugs the owner; it costs about 1.5 s once per monitor plug-in, and the switch still works.
- Keep step 1's extra log lines for good? Suggested: yes, as for To do 11 (the log is capped).

## Test
- Claude: the GUI test (unchanged behaviour); the new log lines print.
- User: connect a monitor and Alt+Tab at once, a few times, with the step's build published as the everyday copy; send the log lines.

## Progress
- [x] Step A, measuring only (2026-12-09, tested): the log gives each new panel's parts (window, handle, styles and DWM, moved to its monitor), also for the panels made at start; each switch's calls with their times and its clock time; each panel's time to show. The owner chose to keep these lines for good. How to read them, and the results: docs/research/overlay.md, "Added in To do 13 step A" and "Measured 2026-12-09 evening".
  - Found, with 3 cable plug-ins: making the new panel takes about 1 s, almost all in its handle (854 to 1,068 ms; 8 to 12 ms once warm), even 1 s after WM_DISPLAYCHANGE. In both Alt+Tabs at once, WM_DISPLAYCHANGE came right after the Alt+Tab had made the panel, so the switcher hid and showed again: the panels showed about 3.4 s after the key press. Windows, the thumbnails and the icons are slow then too (about 1 s together). The slow switch didn't come back.
- [x] Step B (2026-12-09/10, tested): (a) a spare hidden panel ("OmniTab spare panel"), made at start the way every new panel starts, goes to a monitor plugged in (`Overlay.MoveTo`); a new spare 10 s after the last display or work-area change, with the switcher closed (2 s in the test copy). (b) A display change that leaves the monitors exactly as the open switcher has them leaves it open. The GUI test reaches the hide-and-show-again path and the spare's use with a test-only "every monitor new" display change (WM_APP + 7). Decisions: docs/decisions.md, 2026-12-09.
  - Found in the owner's tests (docs/research/overlay.md, "Measured 2026-12-09 late" and "2026-12-10"): the spare moved in 65 to 86 ms where making the panel took about 1 s; new spares 5 to 11 ms, so making a window is slow only for a second or two after a plug-in. Key press to shown about 1.0 to 1.15 s, mostly icons (Windows and other programs still slow). (b) wasn't reached: Windows' message came before every Alt+Tab (1.7 to 2.7 s after the plug-in).
  - Left as is (the owner, 2026-12-10): a replug within about 10 s of the last change finds no spare (the panel then took 296 ms).
- [x] Step C (2026-12-10, tested): the slow switch was the harmless key press (SendInput 1,248 ms right after a plug-in), sent although SetForegroundWindow had said yes: the window's program just hadn't taken the front at the check right after (so in 9 of 20 switches of the owner's log). Now the first yes waits for the window, up to 200 ms, for every switch; with no window in front then, the switch ends ("said yes, but no window was in front after 200 ms"), without the key press or AttachThreadInput. The GUI test checks it with a busy test window (`TestWindows.KeepBusy`). Details: docs/research/alt-tab.md, "Why the switch sent that key press at all"; docs/decisions.md, 2026-12-10.
  - The owner chose not to hunt for the program whose keyboard hook makes SendInput slow.
  - Measured in the owner's test: all 39 switches "SetForegroundWindow worked" (waits 6 to 126 ms). But the hook's own key press at an Alt+Tab, sent inside its callback, took 861 and 799 ms right after two plug-ins (logged on the next switch's line, "the hook's harmless key press at the last Alt+Tab took N ms"). The hook kept working; whether Windows let that Tab through isn't known (the owner didn't notice Windows' switcher).
- [ ] Step D: send the hook's harmless key press at an Alt+Tab from another thread, so the hook's callback never waits for other programs' hooks (owner, 2026-12-10: yes). Suggested: queue it to the thread pool from `KeyboardHook.OnKey`, time it there, and log a slow one (200 ms or more) as its own line through a callback the app posts to its thread, replacing `TakeOpenKeyMilliseconds` and the switch line's note. Drawback to test by hand: at a slow moment the press may come after Alt's release, so Notepad may underline its menu letters once; normally it comes within a few ms. Test: the owner's Notepad check (quick Alt+Tab taps, no menu letters), plug-in Alt+Tabs; the GUI test can't reach the hook (its copy has none).
