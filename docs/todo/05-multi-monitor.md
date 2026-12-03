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
- All monitors + filter on, and the cursor's monitor has no windows: suggested: that overlay says "No windows on this monitor", and releasing Alt does nothing.
- The cursor moves to another monitor while Alt is held, filter on: suggested: the selection jumps to that monitor's most recent window.
- Filter on and a quick tap of Alt+Tab: suggested: the previous window on the cursor's monitor.
- Up and down arrows when rows differ per monitor: suggested: they follow the rows on the cursor's monitor.

## Test
- Claude: unit tests for every mode and filter combination, empty monitors included; the GUI test on all monitors; screenshots of each.
- User: every mode on the three real monitors; sharp text at 100 % and 150 %; unplug and replug a monitor while OmniTab runs and while the switcher is open.
