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
- ~~OmniTab becomes a WinExe here~~ Changed 2026-12-02: the console stays until To do 6 (docs/decisions.md).
- Switching: restore if minimized, inject a harmless key (`KeyboardHook` already sends one, VK 0xE8, when the switcher opens), SetForegroundWindow; if the window isn't in front after a short wait, AttachThreadInput as the fallback. Log which way worked, to see how often the fallback is needed.
- ~~Minimized windows may have no live thumbnail (untested): show the icon large instead.~~ Tested 2026-12-02 (step C): they show their last image (docs/research/overlay.md).
- A quick Alt+Tab (tap) should switch without flashing the overlay: show it only after a short delay.

## Ask the user
- Tile layout: suggested: rows of equal-height tiles in each window's own shape, like Windows 11.
- The delay before the overlay shows: suggested: 100 ms.

## Test
- Claude: unit tests for the layout (1, 5, 30 windows; very wide and tall ones); the checks.
- User: switch to ordinary, minimized, maximized, full-screen and Store-app windows; 20 fast Alt+Tabs in a row end on the right window each time; the overlay never takes the focus; Esc cancels; clicking a tile works.

## Progress
Four steps, one chat each; switching comes first, so it's tested alone while the console still shows which way worked. Answers (owner, 2026-12-02, all as suggested): switching first; the console stays until To do 6 (docs/decisions.md); tiles in rows of equal height, each in its window's shape (very wide or tall ones clamped), icon and title above the thumbnail, the panel centred, tiles shrink until all fit (no scrolling); the overlay shows after 100 ms; Up and Down move by row (docs/decisions.md); opaque dark if only that shows thumbnails (docs/decisions.md). Minor choices: Windows' accent colour for the selection; the panel at most 90 % of the monitor's work area; icons read with a time limit (a hung app shows no icon); Store apps' icons from the shell; the switched-to window moves to the front of the MRU list at once; minimized windows restored without waiting on the app (ShowWindowAsync).
- [x] A (2026-12-02): Switching, no overlay yet. `WindowSwitcher.SwitchTo`: ShowWindowAsync(SW_RESTORE) if minimized; then SetForegroundWindow, again after the harmless key (`KeyboardHook.SendHarmlessKey`, now public), then AttachThreadInput (skipped when the window in front hangs); `App` prints one line per switch with the way that worked and moves the window to the front of the MRU list at once. No unit test (all Win32; To do 4's GUI test covers it). The owner's test: all passed, and SetForegroundWindow alone worked every time, admin Task Manager included (docs/research/alt-tab.md). For D: a click on a tile is the case where Alt may not be held, so watch the fallbacks there. README Status now says Alt+Tab switches.
- [x] B (2026-12-02): The overlay with titles and the selection. Window-type test (docs/research/overlay.md):
  - All three types showed live thumbnails and rounded corners.
  - DWM draws a thumbnail over the window's own content (was untested).
  - Acrylic is a flat grey on a window that's never active.

  Chosen: a normal window with an extended DWM frame, 90 % #202020 (80 % distracted) (docs/decisions.md). Built:
  - `TileLayout` in Core, with unit tests.
  - `Overlay`: non-activating and topmost; placed with SetWindowPos in pixels, centred in the primary monitor's work area; accent border from `SystemColors.AccentColorLight2`.
  - `WindowReader.ReadSize`, and the 100 ms delay in `App`.

  For C: `Tile.Thumbnail` is the rect for DwmUpdateThumbnailProperties, in the overlay's client pixels; a grey shape fills it now. The title row (24 DIP) has room for the icon left of the title. For D: `Tile.Row` gives the rows. The owner's test: all passed.
- [x] C (2026-12-02): Icons and live thumbnails. Tested first (docs/research/overlay.md):
  - Minimized windows have a thumbnail (their last image), so no large icon.
  - The thumbnail's source size is the visible frame, so no cropping.

  Built:
  - `Overlay.Prepare` registers the thumbnails while hidden and lays the tiles out by their source sizes, which replaces `WindowReader.ReadSize` (a window minimized from maximized is now monitor-shaped). `Dismiss` hides the panel and releases them.
  - `IconReader`, called in `Reveal`: WM_GETICON with a time limit, then the class icon, then a Store app's icon from the shell.

  No unit test (all Win32; To do 4's GUI test). For D: `Dismiss` (not `Hide`) closes the switcher. The owner's test: all passed.
- [x] D (2026-12-03): Clicking a tile, Up/Down by row, and hover. Built:
  - Core: `TileLayout.TileAbove`/`TileBelow` (nearest centre in the next row, the left one of a tie, no wrap) and `TileAt`; `Selection.MoveTo`; `SwitchCommand.Up`/`Down`; `KeyRules.EndSwitch`.
  - While switching, every key but Alt, Shift, Ctrl and the Windows keys is swallowed (owner, docs/decisions.md).
  - `Overlay`: a press and release on one tile raises `TileClicked`; a light background under the mouse (the owner asked during the test). `App` tells the hook the switch ended (`KeyboardHook.EndSwitch`, a posted message), then switches as on Alt's release.

  The owner's test: all passed. After a click with Alt held, Notepad shows no menu letters, so no harmless key is sent after a click (docs/research/alt-tab.md). Untouched review notes: a Tab within a millisecond of a click is swallowed (no person is that fast); Alt+Shift+Tab passes Shift with nothing between Alt and Shift (To do 2's test: no language switch).
