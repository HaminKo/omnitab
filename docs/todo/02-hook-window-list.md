# To do 2: Keyboard hook, window list and MRU order (medium)

Goal, in the user's words: "hook + suppress native Alt+Tab + console-logged window list" (stage 1 of the spec).

## Problem / Goal
Alt+Tab no longer opens Windows' switcher; instead the console prints the windows in the order Alt+Tab would show them, and which one is selected as keys are pressed. Nothing is switched yet.

## Read first
- docs/spec.md, Core behavior 1 and 2; docs/decisions.md (Alt's release, removed hook).
- https://learn.microsoft.com/en-us/windows/win32/winmsg/lowlevelkeyboardproc

## Approach
Points marked (untested) are general knowledge: test them first, the cheapest way.
- The hook runs on its own thread with a message loop and only does the minimum (decide, post to the app's thread), well under the 1-second limit.
- Swallow Tab, arrows and Esc while switching, never Alt itself. Pass Ctrl+Alt+Tab and everything else on with CallNextHookEx. Ignore input OmniTab injected itself (a marker in dwExtraInfo).
- The program in front sees Alt go down and up with nothing between, so it may open its menu bar (untested). Known fix: inject a harmless unassigned key (VK 0xE8) while Alt is held.
- Alt released where the hook can't see it (lock screen, UAC prompt): while switching, check GetAsyncKeyState(VK_MENU) on a timer and cancel when Alt is up.
- Windows removed the hook: there is no notice, so it needs a check (for example, reinstall the hook on a timer while not switching).
- Core gets plain records (visible, cloaked, styles, owner, title, class), filters and orders them; the app fills those records from EnumWindows and friends.
- MRU: at start the EnumWindows order (front to back), because there is no history before OmniTab runs; then EVENT_SYSTEM_FOREGROUND moves a window to the front.
- Single-instance lock (a named mutex; user 2026-12-01): a second copy says so and exits, as two hooks at once would be confusing to test.
- `Selection` in Core (start, forward, back, wrap-around) exists from To do 1. It always starts on the second window. Two cases where that's wrong or unclear: opened with Alt+Shift+Tab it should start on the last window (untested), and when the window in front isn't in the list (desktop or taskbar focused, or filtered out) probably on the first (untested). Look at what Windows does first.
- The app is a console program (`OutputType` Exe) until To do 3 makes it a WinExe.

## Ask the user
- Windows on other virtual desktops: suggested: leave them out, as Windows does by default.
- The arrow keys before there is a grid: suggested: left/up = back, right/down = forward.

## Test
- Claude: unit tests for the filter (visible, cloaked, tool window with and without WS_EX_APPWINDOW, owned windows, empty-title shell windows) and for MRU (new, closed, reopened, unknown windows); the checks.
- User: Alt+Tab, Alt+Shift+Tab, arrows and Esc print what's expected; compare the list with Windows' own (OmniTab closed); a second OmniTab started while one runs exits; end OmniTab with Stop-Process while Alt is held, then Alt+Tab and typing work normally; with Task Manager "as administrator" in front, Windows' switcher opens.
