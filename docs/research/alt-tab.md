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
- Compared with Windows 11's own Alt+Tab by the owner (2026-12-02, To do 2 step A; their answer: "I think so", not checked tile by tile): OmniTab's list matched, including the 32x32 window with a hidden owner. Notepad with its "Save as" dialog open: OmniTab shows one tile, "Save as" (class `#32770`), and Windows the same as far as the owner saw. The three-window group was closed by then and wasn't compared.
- Speed (To do 2, step A, Debug build): all 488 top-level windows read and filtered in 9 ms, so reading them fresh at each Alt+Tab is fine.

## Related
- docs/decisions.md 2026-12-02: the owner rule and the removed-hook check chosen from this.

## The keyboard hook
- `LowLevelHooksTimeout` isn't set on the PC. Microsoft gives no default, only the maximum of 1000 ms (Windows 10 1709 and later): "The maximum timeout value the system allows is 1000 milliseconds (1 second)."
- "On Windows 7 and later, the hook is silently removed without being called. There is no way for the application to know whether the hook is removed."
- The callback runs on the thread that installed the hook, which needs a message loop. "The callback function is called before the asynchronous state of the key is updated", so GetAsyncKeyState can't tell the state of the key the callback is about (the other keys are fine).
- Keyboard setup on the PC that matters for tests: docs/local.md.
- So the check "Alt is up although the hook never saw its release" runs on the hook's own thread: there, between two hook calls, Windows' key state already includes every key the hook was shown (To do 2, step B; follows from the quote above, not measured).

### Tested by the owner (To do 2, step B, 2026-12-02)
- Swallowing Tab makes the program in front see Alt go down and up with nothing between: Notepad (Windows 11) then shows its menu key letters (KeyTips) after Alt is released, so the next letters typed go to its menus. Seen; the fix (a harmless key, VK 0xE8, while Alt is held) is To do 2, step C.
- Alt+Shift+Tab with US and Korean layouts: no language switch seen (the owner: "rest of the tests seem good").
- Windows' own Alt+Tab, compared by the owner: with the desktop in front it starts on the first tile, and Alt+Shift+Tab starts on the last tile, as OmniTab does. (The same answer: "seem good"; not looked at in detail.)
- With Task Manager running as administrator in front, the hook sees no keys and Windows' own switcher opens.
- Ctrl+Alt+Del while switching: the hook doesn't see Alt's release, and the timer check cancels the switch.
- OmniTab ended with Stop-Process while Alt is held: Alt isn't stuck afterwards, and Alt+Tab is Windows' own again.

## Sources
- https://learn.microsoft.com/en-us/windows/win32/winmsg/lowlevelkeyboardproc
- https://devblogs.microsoft.com/oldnewthing/20071008-00/?p=24863 (Raymond Chen, 2007-10-08)
