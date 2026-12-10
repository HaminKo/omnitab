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
