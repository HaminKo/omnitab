# Review checklist

OmniTab's own rules, which a review checks the diff against, besides ordinary bugs. Each rule's reason is in docs/decisions.md. A broken rule in the first two groups is must-fix: it can take Alt+Tab or the keyboard from the user.

## The keyboard hook
- Alt is never swallowed, neither its press nor its release. Every other key goes one way from its press to its release: both reach the program in front, or neither does (KeyRules). One exception: the release of a key Windows reports as down is passed on, so the key isn't left stuck down.
- A press more than 2 s after the hook last saw that key is a new press, not a repeat; never for a swallowed Delete while switching, so a held Delete closes one window. The callback reads the key's own state (GetAsyncKeyState) only at the release of a swallowed key.
- The hook's callback returns at once: no SendInput, no log line, no file or registry access, no waiting. It only decides with KeyRules and hands commands on; the harmless key press at an Alt+Tab goes from the thread pool. Reason: Windows waits at most 1 s for it and then removes the hook.
- OmniTab's switcher opens only at Alt with one of its two hotkeys (Alt+Tab and Alt+` by default), without Ctrl, on an Alt press the hook saw; otherwise the key stays Windows' or the program's. The hotkeys reach KeyRules on the hook's own thread (a posted message), never from the app's.
- While switching, only Alt, Shift, Ctrl and the Windows keys pass; the last Alt key's release, Enter, Esc or a click on a tile ends the switch. Once a character was typed, Alt's release and the Alt check no longer end it: keys stay swallowed without Alt until Enter, Esc, a click on a tile or another window coming to the front, and every one of those but the click is decided on the hook's own thread (KeyRules), never only on the app's.
- A removed hook is noticed by Alt being down without the hook having seen it, and installed again then; never on a timer.
- Paused, there's no hook, and commands the hook posted before it went are ignored.
- Keys OmniTab sends itself carry its mark in dwExtraInfo, so its own hook lets them pass.

## Must keep working
- With OmniTab closed, crashed or paused, Windows' own Alt+Tab works, and the Alt key is never left stuck down. Check every exit path of a change: exceptions, early returns, Pause, Exit, a display change while switching.

## Threads
- The switcher, the panels, the menu, the settings window, the settings and the log are used only on the app's thread. Other threads (the hook's, the thread pool) hand work over with Dispatcher.InvokeAsync and never wait for it.
- The display watcher stays on the app's thread, so its changes come in order with posted commands.

## Windows and the front
- The panels never take the front (WS_EX_NOACTIVATE) and keep the title "OmniTab switcher": the owner's notification popups find them by it.
- A switch uses SetForegroundWindow first; AttachThreadInput only as the fallback.
- Positions and sizes are in pixels for the monitor they're on, at its own scale (PerMonitorV2). Only the tray menu may use the primary monitor's scale, as docs/research/tray-menu.md explains.

## The GUI test and its copy
- The test copy (`--gui-test PID`) never takes the front, lists only the test's windows, and never reads or writes the owner's settings file or Windows' Run key; it has its own of each.
- The test drives OmniTab with posted messages and UI Automation only: no real keystrokes, clicks or mouse moves.
- A UI change has its step in src/GuiTest/Program.cs in the same build step; a change to the look updates the screenshots (Screenshots.Names and the list in CLAUDE.md).

## The user's files
- settings.json is saved only through SettingsFile: a temporary file first, then moved over; a broken file is kept as settings.broken.json, never lost.
- Start with Windows touches only HKCU's Run value "OmniTab" and its StartupApproved value.

## Code and repo
- Logic that needs no Win32 call (the window filter, MRU order, selection, tile layout, key rules) goes in OmniTab.Core, with unit tests.
- No new NuGet package (MSTest is the only one, tests only); P/Invoke is declared by hand in NativeMethods.cs. No new warning suppression without an entry in docs/decisions.md.
- Comments say why, in plain words, and still hold after the change: a stale comment is a finding.
- No personal paths, GitHub login or names of the owner's other projects in tracked files (docs/local.md has them).
- A change in behaviour updates the README and docs/guide.md; a new decision goes in docs/decisions.md.
