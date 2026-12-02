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

## Progress
Three steps, one chat each. Answers (owner, 2026-12-02, all as suggested): leave out other virtual desktops; left/up = back, right/down = forward; a removed hook is noticed by a missed Alt (docs/decisions.md); other keys still reach the program in front while switching; one tile per owned-window group, for the window used last; Alt+Shift+Tab starts on the last tile; with the front window not in the list, Alt+Tab starts on the first. The owner compared the last two with Windows' own Alt+Tab in B and found them matching.
- [x] A (2026-12-02): Window list and MRU, no hook. Core: `WindowInfo`; `WindowFilter` (one tile per owner group: the root owner's last active pop-up if it is shown, titled and in the same group, else the root owner); `MruOrder.Arrange` (forgets closed windows; a dialog in front counts for its group's tile). App: `WindowReader`, `ForegroundWatcher`, `NativeMethods`; the lock is a mutex `Local\OmniTab` (a second copy prints a line and exits with code 1). The owner compared the list with Windows' Alt+Tab and found it matching ("I think so"); Notepad with "Save as" open is one tile, "Save as". For B: Windows' own switcher causes several foreground events per second, so printing on every change goes; reading all ~490 windows takes 1-9 ms, so the list can be read fresh at each Alt+Tab. Untouched review notes: an exception in the foreground callback ends OmniTab (the safe way); a failed EnumWindows would empty the MRU history (no case seen).
- [x] B (2026-12-02): The hook on its own thread. Core: `KeyRules` (key in; swallow or pass, plus a `SwitchCommand` out). Alt is never swallowed; every other key goes one way from its press to its release, so a key held since before the switcher opened keeps passing and a swallowed key stays swallowed while held (docs/decisions.md). `Selection` start cases; `WindowFilter.TileOf`. App: `KeyboardHook` (own thread at high priority, message loop, a 500 ms timer that cancels when Alt is up unseen); `App` prints the list on Alt+Tab, then each move. The owner's test: all good, except that Notepad shows its menu key letters (KeyTips) after Alt is released; Alt+Shift+Tab didn't switch the language. Left: releasing one Alt while the other is held ends the switch (no case seen; review note).
- [x] C (2026-12-02): Removed hook and harmless key. `KeyRules` remembers the Alt keys the hook saw go down; `OnAltCheck` returns `AltCheckResult` with `HookMissedAlt` once per Alt press, and forgets missed releases when Windows says Alt is up. Alt+Tab opens only on an Alt press the hook saw (owner, docs/decisions.md). `KeyboardHook` removes the old hook, installs a new one and tells `App`, which prints a line; it sends VK 0xE8 down and up (SendInput, marked in dwExtraInfo, skipped by its own hook) when the switcher opens. Temporary console commands `unhook` and `stall` (12 key events past Windows' time limit); To do 3 removes them with the console. The owner's test: all good; Notepad shows no menu letters after Alt+Tab; a real removal (12 timeouts) is noticed and undone (docs/research/alt-tab.md). Untouched review notes: a hook removed while Alt is held is noticed only after a check sees Alt up (no case seen); whether Alt held in a window running as administrator causes reinstalls wasn't reported. README unchanged (its Status still fits).
