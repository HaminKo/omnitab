# To do 5: Overlays on all monitors, and the display modes (large)

Goal, in the user's words: "show the window switcher on ALL monitors at the same time, with a setting to show it only on the active monitor instead" (stage 3 of the spec).

## Problem / Goal
The main feature. All modes work and are chosen in the settings file (the tray menu follows in To do 6).

## Read first
- docs/spec.md, Display modes; docs/local.md for the monitor layout; what To do 3 built.

## Approach
Likely split: step A one overlay per monitor with a shared selection; step B active monitor only (both definitions); step C the window filter; step D monitors plugged in and out.
- One selection model in Core; the overlays only show it.
- Each overlay is laid out for its own monitor's size and scaling, so tiles can break into rows differently. The selection follows the window, not the tile's place.
- Every overlay has its own thumbnails (windows times monitors). Measure the time to open with about 30 windows on three monitors before deciding on any limit.
- A window's monitor: MonitorFromWindow (for a minimized window it uses the place before minimizing).
- Monitors changing: WM_DISPLAYCHANGE closes an open switcher; overlays are made again at the next Alt+Tab.
- From To do 3 step B's review: the one overlay is made once, at (0, 0) of the primary monitor then, and reads its scale with GetDpiForWindow before it's moved. If another monitor with a different scale becomes primary while OmniTab runs, the move then changes the window's DPI under the layout. The rule above (overlays made again) fixes it; or read the target monitor's DPI before laying out.

## Ask the user
Answered 2026-12-03 (the owner took every suggestion; docs/decisions.md, "How the modes behave" and "The display modes are read from the settings file"):
- All monitors + filter on, and the cursor's monitor has no windows: that overlay (and every empty one) says "No windows on this monitor", and releasing Alt does nothing.
- The cursor moves to another monitor while Alt is held, filter on: the selection moves to that monitor, starting on its most recent window; each monitor keeps its own selection for the switch; the other panels show none.
- Filter on and a quick tap of Alt+Tab: the previous window on the cursor's monitor.
- Up and down arrows when rows differ per monitor: they follow the rows on the cursor's monitor, or of the only panel.
- Active monitor only, the cursor moves to another monitor: the panel stays where it opened.
- Choosing the mode: `%APPDATA%\OmniTab\settings.json`, read at start and by the console command `reload`.

## Progress
- [x] Step A (done 2026-12-04): a panel on every monitor, the same list and selection.
  - Built: MonitorInfo (Core), MonitorReader, Overlays (one Overlay per monitor, made again at an Alt+Tab when the monitor list differs; icons read once at the largest scale, shared). Up/Down follow the rows of the mouse's monitor's panel.
  - Windows gives a hidden window its new monitor's DPI at once, WPF only at Show(): each panel is laid out at its monitor's scale and stretched until WPF catches up (docs/research/overlay.md). No limit on panels: the time to open stays inside the 100 ms delay.
  - GUI test: a centred panel per monitor with the same tiles and selection; the `scale` screenshot.
  - For step B: Overlays decides nothing yet; which monitors get a panel goes into Core, and Overlays shows only those.
- [x] Step B (done 2026-12-05): the settings file and "active monitor only" (cursor / foreground).
  - Built: Settings (Core; System.Text.Json, keys and values in any case, comments; a misspelt key or bad value makes the file broken: the defaults, the reason printed), PanelMonitors.Choose (Core: unknown monitors fall back to the mouse's, then the primary), SettingsFile, `reload` (used from the next Alt+Tab on). Overlays prepares only the chosen panels (`_used`); Rows, Select and Reveal use only those.
  - The window in front's monitor: MonitorFromWindow (nearest) of that window itself, only when it has a tile.
  - `onlyWindowsOnThisMonitor` is read but only prints "comes in step C".
  - User docs: docs/guide.md (the file format and `reload`); the README links to it.
  - GUI test: SettingsMessage (one bit per setting); one panel on the right monitor for cursor and foreground. TestWindows.MoveNextTo puts a test window off-screen in the middle of a monitor's side (next to a corner another monitor can be nearer; docs/research/gui-testing.md): step C can reuse it.
- [x] Step C (done 2026-12-06): the window filter.
  - Built in two halves, the refactor first (no visible change): WindowInfo.Monitor (MonitorFromWindow, nearest); SwitcherLists and PanelList (Core): with the filter each panel has its own list and selection, without it they share one. `Active` is the mouse's monitor's panel (at the start, without one there, the primary's, else the first); the keys, Up/Down and releasing Alt use it. With the filter only the active panel shows its selection.
  - Each filtered panel starts on its second window when the window in front is its first, else on its first; backward on its last. In active mode a window on a monitor without a panel is left out.
  - The mouse's monitor is read every 50 ms while the switcher is open (filter and more than one panel only) and again at each key.
  - The owner's choices ("go with your suggestions"): with the filter every empty panel says "No windows on this monitor" (the switcher's dark look, just big enough for the text) and releasing Alt there does nothing; without it and no windows, nothing shows, as before. The console prints each monitor's list and a line when the selection moves to another monitor.
  - GUI test: test windows next to two monitors (window 3's dialog moves with it); the `empty` screenshot.
  - For step D: Overlays.ReadMonitors makes the panels again at an Alt+Tab when the monitors changed; App.CloseSwitcher stops both timers and hides the panels, so a display change can call it.
- [x] Step D (done 2026-12-06): monitors plugged in and out.
  - Built: DisplayWatcher (a hidden top-level window; WM_DISPLAYCHANGE reaches only those). A change while the switcher is open hides it at once; 300 ms after the first change it shows again on the monitors as they are then, each panel with a window that was selected before (SwitcherLists.SelectedWindows and Reselect). The switch goes on meanwhile: keys still move the selection, Alt's release or Esc ends it.
  - The owner's choice, after testing a first version that closed the switcher and ended the hook's switch: "you should still see all the windows without needing to press tab" (docs/decisions.md, 2026-12-06).
  - GUI test: a fake change (posted to the test copy's watcher) hides and shows again with the selection kept; Esc right after a change keeps it hidden. By hand: the fake from PowerShell; a real unplug only with the first version.
  - Left (no case seen): a monitor that fails to read at an Alt+Tab makes the panels again twice; a scale or work-area change while open. The slow first Alt+Tab after plugging in: To do 11.

## Test
- Claude: unit tests for every mode and filter combination, empty monitors included; the GUI test on all monitors; screenshots of each.
- User: every mode on the three real monitors; sharp text at 100 % and 150 %; unplug and replug a monitor while OmniTab runs and while the switcher is open.
