# To do 3: One overlay on the primary monitor, and switching (large)

Goal, in the user's words: "a single overlay on the primary monitor" (stage 2 of the spec), with live thumbnails, icons and titles, and "switch to the selected window reliably".

## Problem / Goal
Alt+Tab opens a switcher on the primary monitor; releasing Alt or clicking a tile switches to that window.

## Read first
- docs/spec.md, Core behavior 1, 3, 4 and "Look"; docs/decisions.md (look, AttachThreadInput).
- What To do 2 built.

## Approach
Likely split, one chat each: step A the overlay with icons and titles; step B switching; step C live thumbnails. Points marked (untested) are general knowledge: test them first.
- DWM draws a thumbnail on top of everything in the overlay (untested), so the selection border, icon and title go around the thumbnail, not over it.
- Which window type can be see-through and still show thumbnails? Three candidates, smallest test each, before building: WPF `AllowsTransparency`; a normal window with DwmExtendFrameIntoClientArea; an opaque dark window.
- Non-activating: WS_EX_NOACTIVATE, WS_EX_TOOLWINDOW, topmost, ShowActivated=false; a click on a tile must not activate it (WM_MOUSEACTIVATE).
- Rounded corners: DWMWA_WINDOW_CORNER_PREFERENCE. Accent color: from Windows' settings.
- Place the window in physical pixels with SetWindowPos, not WPF's Left/Top (mixed scaling, To do 5).
- OmniTab becomes a WinExe here: the console's window list and its temporary test commands `unhook` and `stall` (To do 2, step C) go, and the line printed when the hook is installed again needs another place (a log file?).
- Switching: restore if minimized, inject a harmless key (`KeyboardHook` already sends one, VK 0xE8, when the switcher opens), SetForegroundWindow; if the window isn't in front after a short wait, AttachThreadInput as the fallback. Log which way worked, to see how often the fallback is needed.
- Minimized windows may have no live thumbnail (untested): show the icon large instead.
- A quick Alt+Tab (tap) should switch without flashing the overlay: show it only after a short delay.

## Ask the user
- Tile layout: suggested: rows of equal-height tiles in each window's own shape, like Windows 11.
- The delay before the overlay shows: suggested: 100 ms.

## Test
- Claude: unit tests for the layout (1, 5, 30 windows; very wide and tall ones); the checks.
- User: switch to ordinary, minimized, maximized, full-screen and Store-app windows; 20 fast Alt+Tabs in a row end on the right window each time; the overlay never takes the focus; Esc cancels; clicking a tile works.
