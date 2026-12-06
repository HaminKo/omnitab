# To do 7: Polish, publish profile and README (medium)

Goal, in the user's words: "Look should match Windows 11", "a `dotnet publish` profile for a self-contained single-file exe", and a "README covering install, settings, the elevation caveat, and how to uninstall".

## Problem / Goal
OmniTab looks at home on Windows 11, comes as one exe, and the README tells a visitor everything needed.

## Read first
- docs/spec.md, "Look" and Deliverables; docs/decisions.md (look, publish).

## Approach
Split: step A the look; step B the publish profile; step C the README.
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
