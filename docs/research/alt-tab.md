# Windows' Alt+Tab: the window list and the keyboard hook

Measured 2026-12-01 on the owner's PC (Windows 11 build 26300) with a read-only probe (EnumWindows and friends), unless marked otherwise.

## The window list
- Alt+Tab settings in the registry (`VirtualDesktopAltTabFilter`, `MultiTaskingAltTabFilter`): not set, so Windows uses its defaults. From that: only this desktop's windows; browser tabs don't matter for us.
- 50 visible top-level windows: 14 cloaked (DWM value 1 = by the app, 2 = by the shell), 6 more with WS_EX_TOOLWINDOW (taskbars, the desktop window "Program Manager", pop-up notes), 2 more dropped by the owner rule below, so 28 tiles. No window needed a WS_EX_NOACTIVATE rule or the `ITaskList_Deleted` property (not set on any), and none of the 30 left after the first two rules had an empty title. Windows on other virtual desktops: not looked at (DWM should report them as cloaked 2: general knowledge).
- Store apps: the `ApplicationFrameWindow` is the tile (two were cloaked 2: presumably closed Store apps); the `Windows.UI.Core.CoreWindow` inside is cloaked and drops out.
- Owned windows, two real cases on the PC:
  - A group of three visible windows, each owning the next (main window, window, dialog).
  - A 32x32 window owned by an invisible window.
- Raymond Chen's rule (for classic Alt+Tab, 2007, and "can change at any time"): take the window's root owner; walk down GetLastActivePopup to the first visible one; it is a tile only if that is the window itself. WS_EX_TOOLWINDOW counts as invisible, WS_EX_APPWINDOW counts as having no owner. By that rule the group above is one tile with the dialog's title, and the 32x32 window is a tile.
- A dialog shown without ever being active isn't its group's tile: GetLastActivePopup still gives the owner, so the tile is the main window (measured To do 9 step A: the GUI test's window 3 with its dialog always had window 3's tile). SetActiveWindow on the dialog's own thread makes it the last active pop-up; that thread isn't the foreground's, yet the dialog was in front in 1 of 4 GUI test runs (inferred from the switcher's order, not seen directly).
- Compared with Windows 11's own Alt+Tab by the owner (2026-12-02, To do 2 step A; their answer: "I think so", not checked tile by tile): OmniTab's list matched, including the 32x32 window with a hidden owner. Notepad with its "Save as" dialog open: OmniTab shows one tile, "Save as" (class `#32770`), and Windows the same as far as the owner saw. The three-window group was closed by then and wasn't compared.
- Speed (To do 2, step A, Debug build): all 488 top-level windows read and filtered in 9 ms, so reading them fresh at each Alt+Tab is fine.

## Related
- docs/decisions.md 2026-12-02: the owner rule and the removed-hook check chosen from this.

## The keyboard hook
- `LowLevelHooksTimeout` isn't set on the PC. Microsoft gives no default, only the maximum of 1000 ms (Windows 10 1709 and later): "The maximum timeout value the system allows is 1000 milliseconds (1 second)."
- "On Windows 7 and later, the hook is silently removed without being called. There is no way for the application to know whether the hook is removed."
- When: a Microsoft support blog (2010, Windows 7) says a hook may time out 10 times and is removed at the 11th, "by design". Not checked on Windows 11. The default timeout when `LowLevelHooksTimeout` isn't set: that blog says 300 ms, others say 200 ms; not settled.
- The callback runs on the thread that installed the hook, which needs a message loop. "The callback function is called before the asynchronous state of the key is updated", so GetAsyncKeyState can't tell the state of the key the callback is about (the other keys are fine).
- Keyboard setup on the PC that matters for tests: docs/local.md.
- Right Alt depends on the keyboard layout (measured 2026-12-07, To do 8, with MapVirtualKeyEx on Right Alt's scan code E0 38 for each installed layout): US gives VK_RMENU (0xA5); Korean, with the PC's Korean keyboard driver kbd101a.dll (type 1), gives VK_HANGUL (0x15), and Right Ctrl gives VK_HANJA (0x19). Left Alt is VK_LMENU in both. So with the Korean layout in front, Right Alt isn't an Alt key to the hook (that the hook gets the front program's layout's key: general knowledge, not measured in the hook). While switching it's swallowed like any other key, so it neither ends the switch nor toggles Hangul. The owner's test (2026-12-07, To do 8): with Korean, Left Alt held, Tab, Right Alt tapped: the switcher stayed open and 한/A didn't change. That fits, but doesn't prove which key the hook got (a passed VK_RMENU wouldn't toggle Hangul either).
- So the check "Alt is up although the hook never saw its release" runs on the hook's own thread: there, between two hook calls, Windows' key state already includes every key the hook was shown (To do 2, step B; follows from the quote above, not measured).

### Tested by the owner (To do 2, step B, 2026-12-02)
- Swallowing Tab makes the program in front see Alt go down and up with nothing between: Notepad (Windows 11) then shows its menu key letters (KeyTips) after Alt is released, so the next letters typed go to its menus. Seen; fixed in step C with a harmless key (below).
- Alt+Shift+Tab with US and Korean layouts: no language switch seen (the owner: "rest of the tests seem good").
- Windows' own Alt+Tab, compared by the owner: with the desktop in front it starts on the first tile, and Alt+Shift+Tab starts on the last tile, as OmniTab does. (The same answer: "seem good"; not looked at in detail.)
- With Task Manager running as administrator in front, the hook sees no keys and Windows' own switcher opens.
- Ctrl+Alt+Del while switching: the hook doesn't see Alt's release, and the timer check cancels the switch.
- OmniTab ended with Stop-Process while Alt is held: Alt isn't stuck afterwards, and Alt+Tab is Windows' own again.

### Tested by the owner (To do 2, step C, 2026-12-02)
- One timeout (the `stall` test command: the hook sleeps 1.5 s on one key) doesn't remove the hook: the next Alt+Tab was OmniTab's as usual. Fits the blog's "removed at the 11th".
- 12 timeouts in a row (`stall` changed to 12 key events, 1.2 s each) do remove it: the next Alt+Tab opened Windows' switcher, and OmniTab's missed-Alt check installed the hook again. So a real removal is noticed and undone. The exact count (11 by the blog) wasn't measured.
- `unhook` (OmniTab removes its own hook): the first Alt+Tab is Windows', the check installs the hook again while Alt is held, the next Alt+Tab is OmniTab's.
- The harmless key (VK 0xE8 down and up with SendInput when the switcher opens, marked in dwExtraInfo so OmniTab's hook lets it pass): Notepad no longer shows its menu key letters after Alt+Tab; a plain Alt tap still shows them.
- Holding Alt with Task Manager running as administrator in front: the owner found the tests good, but didn't report whether it caused reinstalls (at most one per Alt press by design). Alt+Tab there stays Windows' own.
- OmniTab ended with Stop-Process while switching: Alt isn't stuck, Alt+Tab is Windows' own again.

## Switching to the chosen window
- Before testing, the spec said SetForegroundWindow alone is unreliable (Windows' rules on which program may change the window in front). Microsoft: Windows allows SetForegroundWindow again "if the user presses the ALT key"; while switching, the user always has.
- OmniTab tries three ways, each only if the one before failed, and prints which worked (To do 3, step A): SetForegroundWindow; again after a harmless key press; with AttachThreadInput (skipped when the program in front hangs). A minimized window gets ShowWindowAsync(SW_RESTORE) first.
- Tested by the owner (2026-12-02): on releasing Alt, SetForegroundWindow alone worked every time: ordinary, Store-app (Calculator), minimized (came back maximized), full-screen, Task Manager running as administrator (minimized; it came back), and 20 fast Alt+Tabs in a row. The two fallbacks were never needed. ~~Not yet tested: a click on a tile (To do 3, step D), where Alt may not be held.~~ Wrong about Alt: the switcher is open only while Alt is held, so a click always comes with Alt down.
- A click on a tile (To do 3, step D), tested by the owner (2026-12-03): the switch worked, and no fallback was reported (the console prints the way). Alt released after a click on Notepad's tile: no menu key letters, `x` was typed. So the new window doesn't react to an Alt release whose press it never saw, and no harmless key is sent after a click.
- **A slow harmless key press right after plugging in a monitor (measured 2026-12-10, To do 13 step B's test):** about 1.7 s after a cable plug-in, Alt was released before the panels showed; SetForegroundWindow was refused, and the harmless key press (SendInput, VK 0xE8 down and up) took **1,248 ms** (normally 6 to 82 ms in the same log), then SetForegroundWindow failed again, AttachThreadInput had nothing to attach to (no window in front): "FAILED; in front: no window", 1,259 ms in all. The next Alt+Tab waited 934 ms for OmniTab's thread. Probably the same as the 1,479 ms switch of 2026-12-09 morning ("worked only with AttachThreadInput", which call then wasn't logged). Cause not known; a guess, not checked: SendInput passes through every program's low-level keyboard hook, and one of them answers slowly right after a plug-in (Windows waits for each up to its hook timeout, about 1 s; `LowLevelHooksTimeout` isn't set in HKCU\Control Panel\Desktop here, so Windows' default). Seen twice, both right after a plug-in.

## Closing a window (To do 9)
- OmniTab posts WM_SYSCOMMAND / SC_CLOSE, as the title bar's X and Alt+F4 do (general knowledge): the program handles it as a close by the user, so it can ask "Save changes?" or refuse.
- PostMessage to a window of a program with a higher integrity level (running as administrator) fails: "When a message is blocked by UIPI the last error, retrieved with GetLastError, is set to 5 (access denied)." OmniTab logs that and keeps the tile. Not yet tried on the owner's PC (step A's test checklist).
- What Windows' own switcher does with Delete on such a window, on a Store app, or with Delete held: not checked; the owner compares in step A's test.
- Measured in the GUI test (step A): a WinForms window and its owned dialog both close with the posted SC_CLOSE, and a form that cancels the close (as after "Save changes?" and Cancel) keeps its tile.

## Sources
- https://learn.microsoft.com/en-us/windows/win32/winmsg/lowlevelkeyboardproc
- https://devblogs.microsoft.com/oldnewthing/20071008-00/?p=24863 (Raymond Chen, 2007-10-08)
- https://learn.microsoft.com/en-us/archive/blogs/alejacma/global-hooks-getting-lost-on-windows-7 (Microsoft support blog, 2010-10-14)
- https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-locksetforegroundwindow (the Alt key and SetForegroundWindow)
- https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-postmessagew (PostMessage and UIPI)
