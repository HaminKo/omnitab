# To do 7: Polish, publish profile and README (medium)

Goal, in the user's words: "Look should match Windows 11", "a `dotnet publish` profile for a self-contained single-file exe", and a "README covering install, settings, the elevation caveat, and how to uninstall".

## Problem / Goal
OmniTab looks at home on Windows 11, comes as one exe, and the README tells a visitor everything needed.

## Read first
- docs/spec.md, "Look" and Deliverables; docs/decisions.md (look, publish).

## Approach
Split: step A the look; step B the publish profile; step C the README. **Changed 2026-12-06:** four steps, see Progress.
- Acrylic or Mica (DWMWA_SYSTEMBACKDROP_TYPE): Windows normally draws it only on active windows (untested). Cheapest tests first: does it show on the overlay as is; does sending the overlay WM_NCACTIVATE make it show; does it still show thumbnails. If none works, the dark look stays.
- Light and dark mode: follow Windows' app mode.
- Publish profile: win-x64, self-contained, single file, native libraries included, compressed. No trimming (WPF doesn't support it). Measure size and start time.
- README: by the README rule (short); details in docs/guide.md. Uninstall: turn off Start with Windows, Exit, delete the exe and `%APPDATA%\OmniTab`.

The owner, 2026-12-06 (testing To do 6 step C): "I also don't like the GUI, I want it to look better". Which part: both, the tray menu (WinForms draws it in its own dated style: square corners, a blue highlight, no dark mode) and the switcher's panels (the owner, 2026-12-06). The menu stays open after a click (docs/decisions.md, 2026-12-06), which a native Windows menu can't do as far as known: restyle the ContextMenuStrip (a ToolStripRenderer) or use a WPF menu. This may also answer To do 12's reason (a).

## Ask the user
- Follow Windows' light mode, or always dark? Suggested: follow Windows.
- An icon: suggested: a simple drawn one, made for this project.

## Test
- Claude: the checks; screenshots in light and dark; the published exe starts, opens the overlay in the GUI test and exits.
- User: the look beside Windows' own switcher; the exe copied to another folder works; the README's uninstall steps leave nothing behind.

## Progress
Split again 2026-12-06 (the owner accepted Claude's suggestion): the look had two things to test, the panels and the tray menu, so they are two steps.
- [x] Step A: the panels' look (2026-12-06, tested by the owner). The owner: "i think the panels are actually fine, but lets add those other options as something we can change in settings". Built: a "Look" submenu (Background: See-through, the default / Blurred / Solid; Colours: Follow Windows, the default / Dark / Light), saved as `background` and `colours` in settings.json; `PanelLook` (src/OmniTab) makes the brushes at each Alt+Tab. Blurred is Windows' acrylic, shown by sending the panel WM_NCACTIVATE before Show() (docs/research/overlay.md). The default look is unchanged (screenshot identical pixel for pixel). GUI test: solid light/dark/Follow Windows by a pixel in the padding, blurred by the DWM backdrop attribute, the submenu's clicks saved; screenshots `light` and `blurred`. The test now waits for the copy's save line before reading the settings file (a read during the save made it fail, docs/research/gui-testing.md).
- [x] Step B: the tray menu's look (2026-12-06, tested by the owner: "it works"). Built: the menu is a WPF `ContextMenu` with OmniTab's own Windows 11 style (src/OmniTab/TrayMenu.xaml: rounded, shadow, even rows, Segoe Fluent Icons ticks and chevron); its colours follow the Look submenu's Colours, and a click on Dark or Light recolours the open menu. A left or right click on the icon opens it (`TrayMenu.OpenAtMouse`, which gives it the front); `TrayMenu.Open` places it itself, box corner at the point, inside the work area (above the taskbar from the tray), as WPF's own placement moved it by the shadow's room (docs/research/tray-menu.md). Items are checkable (UI Automation's Toggle) and stay open after a click, Exit excepted. GUI test: the test copy opens and closes its menu on `ShowMenuMessage`; `TheMenu` checks ticks, keep-open, colours and place; screenshots `menu` and `menu-light`. WPF's Fluent style as is and a restyled WinForms menu were rejected (docs/decisions.md). Open, not seen: the placement after a scale change without signing out.
- [ ] Step C: OmniTab's icon (the tray's and the exe's; its design asked then: suggested, a simple drawn one), and the publish profile.
- [ ] Step D: the README.
