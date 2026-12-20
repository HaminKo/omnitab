# To do 16: A hotkey for each window filter, both changeable in the settings (large)

Model: Opus 5.5 (the hook's key rules and a settings design)

Goal, in the user's words: "Add a hotkey for both modes - the one that only brings up active windows on all monitors and the one that brings up all windows on all monitors - and settings should let you customize hotkeys as well" (2026-12-20).

## Problem / Goal
Today the window filter is one setting (menu and settings window: "Only windows on this monitor"), and Alt+Tab always opens the switcher that way. To change between "each monitor lists its own windows" and "every monitor lists all windows", the owner has to change the setting first. Wanted: two hotkeys, each opening the switcher with one filter, so both are a keypress away. Example: Alt+Tab opens the switcher with all windows on every monitor; Alt+` opens it with each monitor listing only its own windows. In the settings window, the owner can change either key.

Likely steps: A, the second hotkey with fixed keys (key rules, settings file, the filter taken from the hotkey); B, changing the keys in the settings window.

## Read first
- src/OmniTab.Core/KeyRules.cs `CommandFor` (about line 176): Tab with Alt opens the switcher only after an Alt press the hook saw and without Ctrl; Tab moves the selection while switching. The second hotkey goes through the same rules.
- src/OmniTab.Core/SwitchCommand.cs (OpenForward, OpenBack), src/OmniTab/KeyboardHook.cs (the harmless key press at an open), and where App.xaml.cs handles an open.
- src/OmniTab.Core/SwitcherLists.cs about line 125: the filter comes from `settings.OnlyWindowsOnThisMonitor`; it would come from the hotkey that opened the switcher.
- src/OmniTab.Core/Settings.cs and SettingsFile.cs (the saved settings, a broken file kept); src/OmniTab/SettingsWindow.xaml(.cs) and TrayMenu.cs about line 114 (the filter's item in both); src/OmniTab/GuiTestWindow.cs about line 120 (settings sent to the test copy as bits).
- src/GuiTest/Program.cs `OnlyWindowsOnThisMonitor` (about line 810), src/GuiTest/Screenshots.cs ("empty").
- docs/decisions.md: the hook's rules (never swallows Alt; Alt+Tab only on an Alt press the hook saw; which keys are swallowed while switching; the settings window and the menu keep the same items); docs/spec.md "Display modes" (the filter as a toggle); docs/review.md (the hook).

## Approach
- Each hotkey is Alt plus one key; Shift with it goes backwards, as Alt+Shift+Tab does. Only Alt keeps the hook's model: the switch ends at Alt's release, and the hook never swallows Alt. A hotkey without Alt would need a switcher that stays open (Ctrl+Alt+Tab is under Later).
- The keys allowed: Tab and keys that don't type into the search or belong to Windows: ` (VK_OEM_3), and maybe - = [ ] ; ' , . / \. Not letters or digits (they type the search while switching, and Alt+letter opens menus in most programs), not F4 (Alt+F4), not Space (Alt+Space), not Esc or Enter. The two hotkeys can't be the same key.
- In Core, unit-tested: KeyRules gets the two keys; each opens the switcher with its filter (OpenForward/OpenBack carry "own windows" or "all windows"); while switching, either key moves the selection, and the filter stays as it opened.
- Settings: two hotkeys in settings.json, each a key or none (off), so someone who wants one mode only can turn the other off. They replace `OnlyWindowsOnThisMonitor` (see Ask the user); an older file with the filter on starts with the two keys swapped, so Alt+Tab still does what it did.
- Settings window: a line per hotkey, "Alt + [key]": a click on the box, then a key press sets it; Esc keeps the old key; a key not allowed says why. The hook isn't switching then, so the key reaches the window.
- GUI test: posted messages as now (a new command for the second hotkey), never real keys; a step that changes a hotkey in the settings window and checks the saved file.

## Ask the user
- "Only brings up active windows on all monitors": each monitor lists only its own windows (today's window filter)? Suggested: yes.
- The default keys? Suggested: Alt+Tab for all windows, Alt+` (the key left of 1) for each monitor's own windows.
- Does the window-filter setting go away, now that each hotkey has its filter? Suggested: yes; the menu's "Only windows on this monitor" item goes, and the hotkeys are set in the settings window only (a key picker doesn't fit a menu). That changes the decision "the menu keeps every item" (docs/decisions.md): the menu keeps every item but the hotkeys.
- Do the hotkeys also choose every monitor or the active one? Suggested: no, the display mode stays a setting of its own, for both hotkeys.
- Any key at all with Alt, instead of the short list? Suggested: no, the short list: the others break the search, menus or Windows' own shortcuts.

## Test
- Claude: unit tests for KeyRules (each hotkey opens with its filter; Shift goes back; either key moves while switching; Ctrl+Alt with them stays Windows'; a key the hook's Alt press didn't see stays the program's) and for the settings file (the old filter value read into the new keys, a key not allowed, both the same); the GUI test opens with each hotkey and changes one in the settings window; `settings` screenshots.
- User: Alt+Tab and Alt+` (and with Shift) on four monitors; change a hotkey in the settings window and use it; turn one off; Alt+` in a program that uses it (a terminal, a code editor) with OmniTab paused and exited; Windows' Alt+Tab works and Alt isn't stuck with OmniTab paused or exited.

## Answers (user 2026-12-20: "go with your suggestions")
- "Only active windows" is today's window filter: each monitor lists its own windows.
- Defaults: Alt+Tab all windows, Alt+` each monitor's own. An older file with the filter on starts with the keys swapped (Alt+Tab keeps the monitor's own windows); the owner's own file has it on.
- The filter setting goes, with its menu item and checkbox; the hotkeys are set in the settings window only. The menu keeps every item but the hotkeys.
- The display mode stays its own setting, for both hotkeys.
- Keys: the short list (Tab ` - = [ ] ; ' , . / \ or none).
- Changed from the Approach: the settings window picks a key from a drop-down, not by pressing it: OmniTab's own hook catches Alt+Tab while the box would listen, and a list needs no "not allowed" message. Picking the other hotkey's key swaps the two.
- Minor: file keys `allWindowsKey` / `ownWindowsKey` with `"none"` for off; the same key twice in a hand-edited file makes it broken; while switching either key moves, and the filter stays as it opened; all windows off gives Alt+Tab back to Windows.

## Progress
- [x] Step A (2026-12-20): the two hotkeys work. Core: `Hotkey` (Hotkey.cs, with `Hotkeys.VirtualKey` and `Describe`, "Alt+`" or "off"), `Settings.AllWindowsKey`/`OwnWindowsKey` (the old `onlyWindowsOnThisMonitor` read by a private property, swapping the defaults), `SwitchCommand.OpenFilteredForward/Back` with `SwitchCommands.Opens/Open`, `KeyRules.SetHotkeys`; the hook gets the keys by a posted message (`KeyboardHook.SetHotkeys`, from `App.UseSettings`); `SwitcherLists.Open` takes `filtered`. Menu item and checkbox gone; keys changed in the file until step B. The owner tested it.
  - For step B: the settings window calls `_changeSettings(s with { AllWindowsKey = … })`; a pick of the other's key swaps (Core, unit-tested). Labels from `Hotkeys.Describe` without "Alt+" or a list of its own. `settings` and `settings-light` screenshots are out of date until then.
  - GUI test: on 2026-12-20 its switch checks failed with VS Code in front (the "busy program" check failed the same on the last commit), so a run with front failures isn't this to-do's.
- [x] Step B (2026-12-20): the settings window's Hotkeys section at the top: two drop-downs ("All windows on every monitor", "Each monitor's own windows") with the 12 keys and Off (`Hotkeys.Choices`, `KeyName`); a pick of the other's key swaps the two (`Settings.WithAllWindowsKey`/`WithOwnWindowsKey`, unit-tested; a swap with an off hotkey leaves that one off). A GUI test step picks keys through UI Automation and checks the saved file; `settings` screenshots redrawn; README, guide and CHANGELOG say it. The owner tested it.
