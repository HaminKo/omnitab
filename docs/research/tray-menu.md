# The tray menu's look

For To do 7 step B: making the tray menu look like Windows 11's own.

## 2026-12-06: WinForms' menu beside WPF's Windows 11 (Fluent) style (measured once)
A probe (outside the repo, .NET 10.0.15, PerMonitorV2, the primary monitor at 150 %) showed the same items as OmniTab's menu, the Look submenu open, and took a screenshot of each:
- WinForms' `ContextMenuStrip` as OmniTab has it: square corners, a light grey background whatever Windows' mode, checks in a blue box; 421 x 380 px.
- A WPF `ContextMenu` with WPF's own Windows 11 style merged into the menu's resources only (`pack://application:,,,/PresentationFramework.Fluent;component/Themes/Fluent.Dark.xaml`, also `Fluent.Light.xaml`; in the desktop runtime since .NET 9, no NuGet package): rounded corners, a shadow, Windows 11's dark and light colours, a rounded highlight, the chevron of Windows 11. Close to Windows' own menus, but:
  - Checkable items (`IsCheckable`) get a 20 px box in front and are taller: their lines 54 px apart against 48 px for the others (from the screenshot).
  - A submenu's item ("Look") uses another template without the check column, so its text starts 39 px left of the checkable items' text.
  - With `IsCheckable` off, `IsChecked` shows no tick at all.
  - 415 x 618 px with checkable items: about 1.6 times the WinForms menu's height.
- WPF's `MenuItem` handles the right button itself (it overrides `OnMouseRightButtonDown` and `OnMouseRightButtonUp`, checked by reflection), so a right-click picks an item, as in WinForms; `StaysOpenOnClick` keeps the menu open after a pick.
- Its templates (dumped with `XamlWriter`): items 4 px rounded with 4,1 margins and 8,6 padding; the menu and submenus 8 px rounded with a `DropShadowEffect` (depth 6, blur 20, opacity 0.5) on a transparent popup; checks and the chevron from the symbol font (Segoe Fluent Icons).

## 2026-12-06: where WPF puts the menu (measured, To do 7 step B)
- `PlacementMode.AbsolutePoint`: `HorizontalOffset` and `VerticalOffset` are in WPF units at the primary monitor's scale (a point given as pixels / 1.5 on the 150 % primary landed on those pixels). OmniTab converts with `GetDpiForSystem`; the tray is on the primary monitor.
- WPF keeps the menu's whole window inside the monitor's **work area**, room for the shadow included: a window that would reach 27 px into the taskbar was flipped above its point instead (probe, a 300 x 300 unit box in a 12,10,12,18 margin). When a window doesn't fit right of or below its point, WPF flips it to the left or above, with the offsets applied before the flip, so a fixed offset can't make up for the shadow's room on both sides.
- So OmniTab places the menu itself (`TrayMenu.Open`): it measures the menu, puts its box's corner at the point, right of and below it where the work area has room, else left of or above it, and keeps the window with its shadow room inside the work area. For a click on the tray icon (below the work area) the box ends 18 units above the taskbar (Windows 11's own flyouts also float a little above it; not measured). The GUI test checks both: right of and below a point on the primary monitor, and left of and above the taskbar's right end.
- The submenu, a `Popup` with `Placement="Right"` in the item's template, came out about 9 units left of and above where the offsets were worked out to put it (screenshot); its offsets (14, -12) were set by the screenshot, so it touches the menu's right edge with its first item level with "Look". Not explained.

## 2026-12-06: the menu as built (screenshots, To do 7 step B)
- `menu` and `menu-light` in the screenshots: 747 x 831 px with the submenu open on the 150 % primary; rows 49 px apart, every text in one line, ticks and the chevron from Segoe Fluent Icons. The GUI test reads the menu through UI Automation (items are `MenuItem`s, the checkable ones with a Toggle pattern) and its colour from a pixel in Exit's margin.
- WPF's menu opened by the test copy without the front stayed open until closed (every run so far); a real click elsewhere during the test would close it (mouse capture), like other checks that a user's click can upset.
- Open (code review, not seen): `Open` works in the system DPI (`GetDpiForSystem`), as WPF placed `AbsolutePoint` in it on this PC. After the primary monitor's scale is changed without signing out, or for a tray on a monitor with another scale, the menu's size in pixels and where WPF puts it may not match that sum; not tried.
