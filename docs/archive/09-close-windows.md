# To do 9: Closing windows from the switcher (medium)

Goal, in the user's words: "closing windows from our omnitab tool the way the default alt tab does". Agreed 2026-12-03: both ways Windows has, the Delete key and a hover X. Moved here from "Later" in docs/todo.md.

## Problem / Goal
In Windows' own Alt+Tab you can close a window without leaving the switcher: press Delete on the selected tile, or click the X that shows on the tile under the mouse. OmniTab has neither. Example: Alt+Tab, Tab to an old Explorer window, Delete: it closes, its tile goes away, the switcher stays open with Alt still held, and releasing Alt switches to the selected window as usual.

## Read first
- src/OmniTab.Core/KeyRules.cs, `CommandFor` (the keys while switching), and src/OmniTab.Core/SwitchCommand.cs: Delete becomes a new command.
- docs/decisions.md: "While switching, the hook swallows every key except Alt, Shift, Ctrl and the Windows keys", so Delete already reaches only OmniTab.
- src/OmniTab/App.xaml.cs: `OnCommand`, `OnTileClicked` and `Open` (how the list, the selection and the overlay are made).
- src/OmniTab/Overlay.cs: `Hover`, `OnMouseDown` / `OnMouseUp` (a click on a tile switches), `AddTile`, `Prepare`.
- src/OmniTab.Core/Selection.cs and TileLayout.cs: the selection and the layout after a tile goes away.
- src/OmniTab/ForegroundWatcher.cs: a WinEvent hook; the same way can tell when a window is destroyed.
- src/GuiTest/Program.cs: the GUI test (To do 4), which gets a step for this.
- docs/research/alt-tab.md: what Windows' switcher does.

## Approach
- Close the way the title bar's X does: post WM_SYSCOMMAND / SC_CLOSE (or WM_CLOSE) to the tile's window, never kill the process. The program can still ask "Save changes?".
- The tile goes away only when the window is really gone (its destroy event, or a check soon after). Then the list is read again and the panel laid out again, with the selection staying in the same place (the next tile). The last tile closed: the switcher stays open and empty until Alt is released, like Windows (to check).
- The X: drawn on the hovered tile only (hover is already tracked), with its own hit area, so a click on it closes and a click elsewhere on the tile still switches.
- Elevated windows (Task Manager as administrator): Windows blocks posted messages from a non-admin program to them (UIPI), so nothing happens. The tile stays and the console says why.
- Plain code without Win32 calls (the key mapping, the selection after a tile goes) gets unit tests, as decided.
- If To do 5 is done first: the X and the closing work on every monitor's overlay.

## Ask the user
- Does the switcher stay open after a close? Suggested: yes, like Windows; Alt's release then switches to the selected window.
- A window that asks "Save changes?": suggested: its tile stays until the window is gone; the question shows once Alt is released (the overlay is on top until then).
- A tile that is a dialog (e.g. Notepad's "Save as"): close the dialog or the whole program? Suggested: the tile's own window (the dialog), as Windows does (to check in the build).
- Ctrl+W or Alt+F4 as well? Suggested: no, only Delete and the X, like Windows.

## Test
- Claude: unit tests for Delete giving the new command and for the selection after a tile goes; a GUI test step that closes one of the test's own windows with Delete and checks that its tile is gone and the selection moved to the next one.
- User: Alt+Tab, Delete on an Explorer window: it closes, the switcher stays; hover a tile and click its X: it closes; click elsewhere on a tile: it switches as before; Delete on Notepad with unsaved text: the save question comes after Alt is released, and nothing is lost; Delete on Task Manager as administrator: nothing closes, nothing breaks; with OmniTab closed, Windows' own Alt+Tab still works.

## Progress
Two steps, one chat each. Answers (owner, 2026-12-07, all as suggested): the switcher stays open after a close; a window that asks "Save changes?" keeps its tile until it's gone (released on another tile, the question waits behind it); a dialog's tile closes only the dialog, and its main window then takes the tile's place, selected; no Ctrl+W or Alt+F4; one window per Delete press (no auto-repeat); Ctrl+Delete does nothing (Ctrl+Alt+Del must never close a window); the last tile closed: the panels hide and Alt's release ends the switch. Minor choices: WM_SYSCOMMAND / SC_CLOSE posted, never sent; gone = destroyed, hidden or cloaked, checked every 50 ms while a close waits (not a destroy event: close-to-tray apps hide, Store apps cloak); after a close the list is read again but the panels stay on their monitors; the selection keeps its window, or its place when that window closed; an elevated window: the tile stays and the log says why; the X only on the hovered tile, red under the mouse.
- [x] A (2026-12-07): Delete closes the selected window.
  - Core: `SwitchCommand.CloseWindow` from `KeyRules` (a fresh press, not with Ctrl); `SwitcherLists.WithWindows` (same panels and active panel, each keeps its selected window or its place); `MruOrder` hands a closed window's place to its group's top.
  - App: WindowCloser.cs (posted SC_CLOSE; access denied = runs as administrator; gone = destroyed, hidden or cloaked). `App.CloseWindow`, a 50 ms check while a close waits, `LayOutAgain`; Delete does nothing before a panel shows; foreground events don't move the MRU order while switching. `Overlays.Prepare` hides a panel left empty; icons are kept for the whole switch.
  - GUI test `CloseWithDelete`: test window 6 with a dialog (made active on its own thread, so it has the tile), 7 that refuses to close, and Delete before the switcher shows.
  - The owner's test: all good (Explorer, Notepad's save question and Save as, Calculator, Task Manager as administrator, held Delete, a quick Alt+Tab+Delete, Pause and Exit).
  - Left (review notes, decisions.md): a window hiding for a moment while closing loses its tile until the next Alt+Tab; a display change while a close waits resets the selection.
  - For B: a click on the X calls `App.CloseWindow(window, "Click on X")`, the same path as Delete. The test copy ignores the mouse, so the X gets a contract message like `ClickMessage`.
- [x] B (2026-12-08): the X on the tile under the mouse. Owner's answers (all as suggested): titles always leave room for the X; Windows 11's ChromeClose glyph in the title colour, white on red #C42B1C under the mouse; a click needs its press and release on the same part; the X shows at once after a re-layout; the selection keeps its window.
  - Core: `Tile.CloseButton` (a square as high as the title row at its right end; none on a tile whose row is less than twice as wide) and `TileLayout.IsOnCloseButton`.
  - App: Overlay draws the X on the hovered tile and raises `CloseClicked`, which calls `App.CloseWindow(window, "Click on X")`; a double-click's second click (within `GetDoubleClickTime`) is ignored, so it closes one window.
  - GUI test `CloseWithX` (test window 8, its tile goes, the switcher stays, the selection is kept), contract messages for a click on the X and a hover, and the `hover` screenshot.
  - The owner's test: all good.
  - Left (review note, decisions.md): a second click on a window that asks "Save changes?" posts SC_CLOSE again, as a second Delete does.
