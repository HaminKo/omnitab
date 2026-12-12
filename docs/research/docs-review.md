# Docs review before the first public release

On 2026-12-12 a fresh subagent checked README.md and docs/guide.md against the code. It read files only and changed nothing. The owner decides each finding; the decision is written under it. Line numbers are those of 2026-12-12, before any fix.

Result: no claim contradicts the code. The findings are gaps and wording. All 14 decided on 2026-12-12; one question carried to the release (finding 10: the runtime's notice files with the download; decided there, see finding 10).

## Findings, most important first
1. **Missing: uninstall can leave the Start with Windows entry behind.** README "Uninstall" step 1 says untick Start with Windows if it's ticked. The tick shows only when the Run value is this exe and Task Manager hasn't turned it off (`Autostart.IsOn`), so the Run value `OmniTab` stays when Task Manager or Settings turned it off, or when it was ticked from another copy (a moved exe, a `dotnet run` build). Only an untick (`Autostart.Set(false)`) deletes it. Checked in the code by the main session too.
   - Decision (owner, 2026-12-12): fixed. Uninstall step 3's PowerShell block also deletes the `OmniTab` value under Run and Explorer\StartupApproved\Run (`Remove-ItemProperty ... -ErrorAction SilentlyContinue`); step 1's untick stays. Tested on a throwaway key: it deletes a value that's there and says nothing when it isn't.
2. **Missing: the defaults aren't stated, and the guide's sample file isn't the defaults.** guide.md shows `"monitors": "active"`; the default is `all` (Settings.cs). Defaults: every monitor, the mouse's monitor, window filter off, See-through, Follow Windows.
   - Decision (owner, 2026-12-12): fixed. The sample is now the defaults (`"monitors": "all"`; the rest already were: each default is its enum's first value), introduced with "With the defaults, it holds:". No "(the default)" in the menu list.
3. **Missing: the keys of a plain Alt+Tab.** Not in the docs: Alt+Shift+Tab opens with the last window selected and Shift+Tab moves back (Selection.cs); Left and Right move one tile, Up and Down a row (KeyRules.cs); Esc cancels (App.xaml.cs); Ctrl+Alt+Tab stays Windows' own (KeyRules.cs).
   - Decision (owner, 2026-12-12): fixed. A "Keys" section at the top of docs/guide.md, linked from the README's second feature bullet. The Ctrl+Alt+Tab line is from the code (the hook lets it through), not seen on screen.
4. **Unclear: guide.md "Press Esc, or click another window, to close the switcher without switching."** The sentence before uses "click a window" for a tile. What closes it: a click outside the panels brings that window to the front, and any window coming to the front ends a typed switch (KeyboardHook.cs, `KeyRules.OnFrontChanged`).
   - Decision (owner, 2026-12-12): fixed: "Press Esc to close the switcher without switching, or click outside the panels: what you click comes to the front, and the switcher closes."
5. **Unclear: README "OmniTab has no window of its own"**, while it has a settings window. Suggested: "runs in the tray, without a main window".
   - Decision (owner, 2026-12-12): fixed: "OmniTab runs in the tray, without a main window."
6. **Unclear (Windows' behaviour): README "Its icon appears in the tray, by the clock".** Windows 11 usually puts a new program's icon under the hidden-icons arrow (^); the "already running" message says the same.
   - Decision (owner, 2026-12-12): fixed in both: the README adds "if you don't see it, click the ^ arrow there"; the message (App.xaml.cs) says "by the clock, or under the ^ arrow there".
7. **Unclear: guide.md on a broken settings file.** Any mistake (bad JSON, a misspelt key, a number for a word) sets every setting to its default, not only the broken key (Settings.cs). Start with Windows and Pause OmniTab clicks don't save settings, so only a setting change moves the broken file aside.
   - Decision (owner, 2026-12-12): fixed: "One mistake anywhere in the file ... makes OmniTab use the defaults for every setting"; "The next time you change one of these settings" moves it aside.
8. **Minor: guide.md "the mouse's [monitor] when the desktop or the taskbar is in front"** (also SettingsWindow.xaml). The code uses the mouse's monitor whenever the window in front has no tile (Start, a tool window, a window without a title).
   - Decision (owner, 2026-12-12): fixed in the guide only: "the mouse's when the window in front has no tile, such as the desktop or the taskbar". The settings window's line stays (a short hint, right in the common cases).
9. **Minor: guide.md "stays open until you press Enter or Esc"** (typed search). A click on a tile or another window coming to the front also ends it.
   - Decision (owner, 2026-12-12): fixed with finding 4: the bullet ends "and the switcher stays open"; the paragraph above says how it closes.
10. **Minor: Credits.** Complete for the app. MSTest also brings, for the tests only: Microsoft.ApplicationInsights, Microsoft.DiaSymReader, the VSTest packages and Microsoft.CodeCoverage (all MIT). "Its own Microsoft license" is right for Microsoft.Testing.Extensions.CodeCoverage but not for Microsoft.CodeCoverage (MIT). For the release: the self-contained exe holds the .NET runtime, whose runtime pack carries THIRD-PARTY-NOTICES.TXT; a download should go with that notice.
    - Decision (owner, 2026-12-12): the MSTest line fixed ("other Microsoft packages, all MIT except its code coverage extension", linked to Microsoft.Testing.Extensions.CodeCoverage on nuget.org; licenses read from the local NuGet cache). The runtime's notice files with the download: a question for the release's planning step. Decided at the release (owner, 2026-12-12): each release ships `THIRD-PARTY-NOTICES.txt` beside the exe, written by tools/make-notices.ps1 (docs/decisions.md).
11. **Minor: README "the libraries the exe unpacked at its first start".** Each new build unpacks into its own subfolder of `%TEMP%\.net\OmniTab` (10 on this PC); the command deletes them all.
    - Decision (owner, 2026-12-12): fixed with finding 1: "the libraries the exe unpacked", without "at its first start".
12. **Missing (minor): how to update.** Exit OmniTab, then put the new exe at the same path; Start with Windows holds the path.
    - Decision (owner, 2026-12-12): fixed: one line in the README after Install step 3: "To update, choose Exit in OmniTab's tray menu, put the new `OmniTab.exe` in place of the old one, and start it."
13. **Missing (minor):** windows on other virtual desktops aren't listed; a very narrow tile has no X (guide.md says every tile under the mouse has one); letters with Ctrl, AltGr included, don't type; a second start says "OmniTab is already running"; the log holds window titles (matters before posting it in a bug report); the first publish needs internet (the win-x64 runtime packs come from nuget.org).
    - Decision (owner, 2026-12-12): added to the guide: virtual desktops (end of Keys), "a very narrow tile has none" (Closing windows), "The log holds your windows' titles, so read it before you share it" (Log). Left out: Ctrl and AltGr letters (an edge case), the "already running" message (explains itself), internet for the first publish (every .NET build needs it).
14. **Minor wording:** README "Pause" is "Pause OmniTab" in the menu; guide.md "The menu itself takes these colours too": the settings window does too; guide.md's last line on the moved log reads better with the reason first.
    - Decision (owner, 2026-12-12): all three fixed.

## Not verifiable from the code (Windows or other programs)
- With transparency effects off, Blurred looks solid.
- `Get-Content -Wait` keeps reading the log after it's moved (measured once: docs/archive/06-settings-tray.md).
- The Known limitation's premise (an administrator window's keys are hidden from a normal program's hook); the code agrees with it.
- "steam" finding Steam's Friends List window (depends on Steam's file description).

## Checked and found correct
Install, run and publish steps and paths; the uninstall folders and its PowerShell line; every feature in the README's list; the search (what it matches, its order, selection, "Search: " line, "No windows match", staying open once typed); closing windows (Delete, the X, double-click, "Save changes?", administrator windows refused); every tray menu label (TrayMenu.cs); the settings window; the settings file's path, keys and values; Start with Windows per copy and path; Pause; the window filter; the log's path, contents and move to omnitab.old.log; the Known limitation; the anchors the README links to.
