# Decisions

Newest first. Each entry: the date and the decision as the heading; then the reason, who decided, and what was rejected and why.

## 2026-12-26: The hook passes on the release of a key Windows has down, and a press 2 s after a key's last event is a new one (issue #22)
- A swallowed key's release is passed on when Windows reports the key as down (GetAsyncKeyState, read in the hook's callback, gives the state before the event; read only then, as each read can take the "pressed since the last call" bit from another program). Windows never records a swallowed press, so a key it has down got a press the hook missed or answered too late. The log then says "A key's release was passed on: Windows still had the key down.", without the key.
- A press more than 2 s after the hook last saw that key counts as a new press, not a repeat: the hook missed the release. So the first Tab or Enter after a window running as administrator isn't lost. 2 s: Windows' slowest repeat delay is about 1 s, and the hook may answer up to 1 s late. Never for a Delete swallowed before while switching, so a very late repeat can't close a second window.
- Reason: Tab stayed down in Windows after Alt+Tab into and out of a program running as administrator, and PowerToys ignored a shortcut until Tab was released again (docs/research/alt-tab.md, "Keys the hook misses").
- Cost: within the 2 s one press can still be lost, as before; a Delete in the switcher at any time after a Delete there whose release the hook missed. With Filter Keys set to a very long repeat delay, a held key can count as pressed again (a Delete swallowed in the switcher only once that has closed). A Delete held since before Alt+Tab and pressed again by a script over 2 s later closes one window; a keyboard can't do that, as Alt and Tab stop Delete's repeats. If Windows refuses to tell the key's state at that moment, the release stays swallowed and the key down, as before. A key that another program's hook swallows, pressed again from a second keyboard or a script after over 2 s while held and the switcher open, has its release swallowed, so that program can think it still held until its next press and release.
- Decided by: the owner ("go with your suggestions": the lost press, and the log line). Claude chose the rules, changed after Codex's check of the plan.
- Rejected: telling a missed release by the key being up in Windows (a key another program's hook swallows after OmniTab's, as remapping tools do, is never down there, so it could get stuck in that program); the 2 s for Delete too (a late repeat closes another window); no 2 s for any Delete while switching (after a missed release, Delete would go to the program behind the switcher; found by the review); leaving the lost press for later.

## 2026-12-26: GitHub checks every push; global.json keeps the SDK on .NET 10 (issue #24)
- The rule: .github/workflows/checks.yml runs `dotnet build`, `dotnet test` and `dotnet format --verify-no-changes` on every push, on GitHub's Windows Server 2025 computer. Not the GUI test (it opens real windows and takes the front), no publishing or releases. No badge in the README for now; GitHub's email for a failed run is enough.
- global.json (any .NET 10 SDK) holds on every PC, not only on GitHub. Reason: GitHub's computer also has a .NET 11 SDK, and without the file `dotnet` takes the newest one, whose new warnings could fail the build (warnings are errors).
- A pull request runs the checks only when it comes from a fork: a push to the repo's own branch has run them already. Cost: such a branch isn't checked as merged with main.
- Read-only permissions, no secrets, only GitHub's own actions, by major version.
- Decided by: the owner (the checks, no badge, the email, trying it on branch todo24 before it goes into main). Claude chose the rest.
- Rejected: `windows-latest` (it moves to a newer Windows by itself); the SDK pinned only in the workflow (the PC and GitHub could then build with different .NET versions); pinning actions to commit hashes (GitHub's own actions); a NuGet cache (needs a lock file, to save a download of seconds); a .gitattributes (`dotnet format` passes with CRLF and LF files).

## 2026-12-23: To-dos are GitHub issues on a Projects board
- The rule: docs/todo.md and docs/todo/ are gone. To-dos are issues on a private board; rules in docs/tracker.md. #N = To do N from 3 on: #1 and #2 were already taken by two old test issues, so To do 1 and 2 have only their files in docs/archive. The five "Later" ideas are issues #17 to #21, label `someday`. Decisions and research stay in git. An issue closes only when the owner pushes a commit that says "Fixes #N", written after the owner's test.
- Reason: one way to track work in all the owner's projects, which their assistant can also read and update; the list file no longer changes with nearly every commit (measured in another of the owner's projects, which moved first).
- The Tracker line in CLAUDE.md says "this repo" instead of the repo's full name: the owner is the GitHub login, which stays out of tracked files. The tracker script reads it from the git remote.
- The repo is public, so everyone can read the issues and their comments: nothing private goes in them. The board stays private.
- Decided by: the owner approved moving all projects, and leaving #1 and #2 as they are. Claude chose the details while the owner slept: the issue types, no area labels, and no "Public release" milestone yet, as every item of the old release list was finished.
- Rejected: keeping the list in files; renumbering; keeping "Later" in a docs file; the login in the Tracker line.

## 2026-12-20: Two hotkeys, one for each window list, in place of the window filter setting
- Alt plus the all-windows key (Tab by default) opens the switcher with every window on each panel; Alt plus the own-windows key (` by default, the key left of 1) with each monitor's own windows. Shift with either goes back. While switching, either key moves the selection, and the list stays as it opened. Ctrl with them, or an Alt press the hook didn't see, leaves the key to Windows or the program, as Alt+Tab always did.
- The keys come from a short list: Tab ` - = [ ] ; ' , . / \ (VK_OEM codes, named for the US layout), or none to turn one off; with the all-windows key off, Alt+Tab is Windows' again. Saved as `allWindowsKey` and `ownWindowsKey` in settings.json; the same key twice makes the file broken, like any wrong value. An older file with `onlyWindowsOnThisMonitor` on starts with the keys swapped, so Alt+Tab keeps listing each monitor's own windows; the old key is read, never written.
- The window filter setting goes, with its menu item and its checkbox. The hotkeys are set in the settings window only (To do 16, step B), with a drop-down each; the menu keeps every item but the hotkeys. The display mode stays one setting for both hotkeys.
- The hotkeys reach KeyRules through a message to the hook's thread, as EndSwitch does, so KeyRules stays on one thread.
- Reason: the owner wants both lists a keypress away. Only Alt keeps the hook's model (the switch ends at Alt's release, Alt is never swallowed); letters and digits type the search and open menus with Alt; F4, Space, Esc and Enter are Windows' or the switcher's. A drop-down rather than "press the key": OmniTab's own hook would catch Alt+Tab pressed into the box, and a list needs no "not allowed" message.
- Decided by: the owner ("go with your suggestions", 2026-12-20; Claude's suggestions in To do 16).
- Rejected: any key with Alt (breaks the search, menus and Windows' shortcuts); hotkeys without Alt (they'd need a switcher that stays open, under Later); keeping the filter as a setting beside the hotkeys (two ways to say the same thing); a key picker that records a press; the hotkeys in the menu (13 choices each don't fit it); each hotkey also choosing the display mode.

## 2026-12-12: Version numbers from the first release, 0.1.0; a release ships OmniTab.exe and THIRD-PARTY-NOTICES.txt
- Version: Semantic Versioning, in Directory.Build.props (`Version`, the only place). The exe's Details show it with the commit after a + ("0.1.0+…"); the log's start line still shows the commit only. CHANGELOG.md holds what each version gives users, without link references at its bottom (the repo URL holds the login).
- First release 0.1.0: the first version other people run; 1.0 once others have used it.
- Release files: `OmniTab.exe`, without the version in its name, so an update replaces one file and Start with Windows keeps its path; and `THIRD-PARTY-NOTICES.txt`, written at each release by tools/make-notices.ps1 from the .NET runtime packs the publish used (.NET's and Windows Desktop's MIT licenses, the runtime's third-party notices), since the self-contained exe holds that code (docs/research/docs-review.md, finding 10).
- The README installs from the latest release (a relative link, `../../releases/latest`, so the login isn't in it), with a line on Windows' "protected your PC" warning for the unsigned exe; building it yourself stays as a short part.
- The release commit comes before the publish, so the exe names the commit that gets the tag. Steps: docs/release.md.
- Decided by: the owner ("go with your suggestions", 2026-12-12; Claude's suggestions).
- Rejected: 1.0.0 (says "settled" before anyone else ran it); the version in the exe's name (a new name at each update, and Start with Windows would still point at the old one); a zip with the exe and the notices (one more step to install and to update); no notices file (the MIT licenses ask for their notice with every copy); release automation (no CI, and the build needs this PC).

## 2026-12-12: The public repo is a new GitHub repo with the history rewritten; the old one stays private as omnitab-archive
- The "Nothing private" check (before a public release) found the text of the files and the history clean, but in the README picture (docs/images/desktop.png) the titles of the middle monitor's tiles named the owner's other projects: about 5 px tall, yet partly readable when zoomed. Those titles are now blurred (their icons kept, nothing else changed), and the picture's commit was rewritten to hold the blurred copy; only it and the commits after it got new IDs.
- The repo on GitHub is renamed omnitab-archive and stays private with the old history; a new repo takes the old name and gets the rewritten history, so the old picture is in none of its commits.
- Reason: a fix in a new commit leaves the old picture one click away in the file's history on GitHub; a force push to the same repo leaves the old commit reachable by its ID, and short IDs can be guessed once the repo is public.
- Decided by: the owner ("go with your suggestions", 2026-12-12; Claude's suggestions).
- Rejected: a new repo with one clean commit (the public repo would lose its history); blurring in a new commit only; leaving the picture as it was (the names are tiny, but they stay out of the repo); force-pushing the rewritten history to the same repo. Kept as they are: the repo's commit identity on every commit (chosen for this repo on 2026-12-01), and the readable titles on the other monitors' panels (left unblurred when the picture was made).

## 2026-12-12: MIT license, copyright "the OmniTab authors"
- LICENSE at the repo root holds the standard MIT text, "Copyright (c) 2026 the OmniTab authors"; the README names it in a "License" section after Credits.
- Reason: the shortest common license; anyone may use and change the code as long as the notice stays; the same license as .NET, WPF and Windows Forms, the only things in Credits the program ships with, so nothing clashes. "The OmniTab authors" (the form big projects use, such as "The Go Authors") because the GitHub login stays out of tracked files; the copyright doesn't depend on the line.
- Decided by: the owner ("go with your suggestions", 2026-12-12; Claude's suggestions).
- Rejected: the owner's name or login on the line (the login stays out of tracked files).

## 2026-12-12: The README's first picture is the owner's own desktop, with the switcher on all four monitors
- docs/images/desktop.png: the owner's screenshot of every monitor with the switcher open, scaled to 2000 px wide, the gaps between the monitors transparent. Blurred in the copy: everything outside the panels (the owner's windows, a game among them), and inside them the tiles of private windows (games, another of the owner's projects, the Notepad windows, a chat server). The full-size original stays out of the repo. The GUI test's `switcher` close-up stays below it.
- Added the same day by the "Nothing private" check: the titles on the middle monitor's panel blurred too, as they named other projects (entry above).
- Decided by: the owner (the picture "is fine", then "blur if things are an issue", 2026-12-12; the parts to blur were Claude's suggestion).
- Rejected: retaking it on an empty virtual desktop with only plain windows (the retake still showed the same windows); a GUI-test picture of every monitor with test windows only (clean and repeatable, but not a real desktop).

## 2026-12-12: The search also matches the window's program, read for the tiles at each Alt+Tab (To do 15)
- A window matches when its title, its program's description (the exe's version info, such as "Google Chrome" or "Steam Client WebHelper") or its program's file name without ".exe" ("chrome") holds the text, case ignored. A Store app's frame window (ApplicationFrameHost.exe) is matched by its app's name from the shell, by the window's app ID, as for its icon; "ApplicationFrameHost" itself isn't matched, or "app" would find every Store app. A window whose process can't be read is matched by its title only.
- Read at each Alt+Tab (and after a closed window), only for the windows that get a tile: each window's process and exe path; descriptions are kept by path and app names by app ID while OmniTab runs. Measured 2026-12-12 on this PC: 0.3 to 0.4 ms for 44 windows of 22 programs with the names kept, about 0.3 ms more per program the first time (docs/research/overlay.md). The Alt+Tab log line shows the time; each tile's log line ends with its program's names.
- The search line's label is "Search: " (was "Search titles: "). The tiles don't show the program's name.
- Reason: the owner's test of To do 14: "steam" didn't find Steam's "Friends List" window.
- Decided by: the owner ("go with your suggestions", 2026-12-12; Claude's suggestions).
- Rejected: only the description or only the file name (both cost the same, and each finds windows the other misses: "google" or "steamwebhelper"); reading the programs only at the first typed key (less work for a quick Alt+Tab, but more code for under 1 ms); the real app's process through a Store app's CoreWindow child (it isn't there while the app is minimized or suspended; the app ID works always); the program's name on each tile (a change of look nobody asked for).

## 2026-12-11: Once typed, a switch ends only by Enter, Esc, a click on a tile or another window coming to the front; all but the click are the hook's rules (To do 14 step C)
- `KeyRules` remembers whether a character was typed in this switch (Backspace alone doesn't count). From then on, Alt's release and the timer's Alt check no longer end the switch; every key but Alt, Shift, Ctrl and the Windows keys stays swallowed without Alt held. Tab, Shift+Tab and the arrows move the selection with or without Alt; a new Alt press and release does nothing.
- Enter switches to the selected window, in every switch (also a plain Alt+Tab with Alt held, like a click); on a "No windows match" panel it closes the switcher and switches to nothing, as Alt's release does there.
- Another window coming to the front ends a typed switch without switching, unless the window that was in front closed or hid (Delete on it). Windows reports the front to the hook's own thread (a WinEvent hook beside the keyboard hook), so it works when the app's thread is stuck, and the hook decides the end itself, with no message from the app that could arrive after the next Alt+Tab. The Windows key needs no rule: alone it opens Start, which takes the front.
- Why it's safe: Esc, Enter and the front check are all in the hook, so a stuck app keeps keys swallowed only until Esc, Enter or a click on another window. This replaces the lost-Alt check (within 0.5 s) as the safety net once typed.
- Once typed, every panel shows, also with the text erased and no windows at all ("No windows match"), as the switcher no longer closes at Alt's release (found by the review: without it, an empty panel hid and keys stayed swallowed with nothing on screen). A new Alt press in a typed switch gets the harmless key press, as at Alt+Tab, so the window in front doesn't open its menu at Alt's release.
- Cost: a click into the window that was already in front doesn't change the front, so the switcher stays open then; Esc closes it. Also ending it, the safe way: Delete on a Store app or a program that minimizes instead of closing, when it is the window in front (its window still counts as there: the cloaked check asks DWM, which the hook's thread mustn't wait for), and a "Save changes?" that comes to the front.
- Accepted (the review; no case seen): if Windows removes the keyboard hook during a typed switch, the panels stay up while keys reach the window behind (Enter there could send a half-typed line), until a click on a tile or another window, or an Alt press, which installs the hook again. Before, the Alt check ended such a switch within 0.5 s; a removed hook can't be noticed without Alt, and the hook's callback no longer sends input (To do 13 step D), the one known cause of a removal. Also: a click on a tile in a typed switch, a new Alt+Tab right after, and a hook thread slow to read the click's message could end the new switch in the hook only (the next Alt+Tab or a click recovers; the keyboard stays usable).
- Decided by: the owner ("go with your suggestions", 2026-12-11; Claude's suggestions).
- Rejected: deciding the front change on the app's thread with its ForegroundWatcher (no help when that thread is stuck, and its "end the switch" message to the hook could end the next Alt+Tab's switch instead); a mouse hook so any click outside the panels closes it (one more hook on every mouse event, for the click into the window in front; a Someday to-do if it bothers the owner); a time limit without keys (with the front check in the hook it adds little, and it would close a switcher being read); Alt's release switching again after a new Alt press (one rule is easier: once typed, only Enter or a click switches); a hint "Enter: switch" on the search line (a change of look; the owner knows the rule).

## 2026-12-11: Once typing started, the switcher stays open after Alt's release; the typed text shows at the top of each panel (To do 14, steps B and C)
- Step B: a line "Search titles: " and the typed text at the top of each panel, shown only once something was typed, so a plain Alt+Tab looks as before.
- Step C: once a character was typed in a switch, Alt's release no longer ends it; typing goes on without Alt; Enter or a click on a tile switches; Esc, or another window taking the front, closes it. Esc and Enter end the switch inside the hook's rules, so a hung app can't keep keys swallowed (the lost-Alt check, which ends a switch within 0.5 s, can't work without Alt held). Its other details: the entry above.
- Replaces "the switcher still closes at Alt's release" in the entry below, and its rejection of staying open.
- Reason: the owner's first test of step A: typing with Alt held is very hard, and nothing showed what was typed, or that the search looks in the whole title (also the part a tile cuts off).
- Decided by: the owner ("go with your suggestions", 2026-12-11; Claude's suggestions).
- Rejected: Ctrl+Alt+Tab, a switcher open from the start (three keys to open, and it doesn't help Alt+Tab then typing; still under Later); a hint line on every Alt+Tab (clutters the quick switch).

## 2026-12-11: Typing while Alt is held narrows the switcher's tiles to the matching titles (To do 14)
- While switching, A to Z, 0 to 9 (the number pad too) and Space add to a search text; Backspace removes its last character. The keys are read from their virtual-key codes, not the layout's characters, so the US and Korean layouts type the same; Hangul titles can't be found. Letters with Ctrl held don't type. A held key repeats, as in a text box. The keys were swallowed while switching already, so the hook's rules don't change.
- Each panel lists only the windows whose title holds the text, anywhere, case ignored, in MRU order; with the window filter each monitor searches its own. The selection starts anew at each key, one step from the window in front as at Alt+Tab: the first match, or the second when the first is the window in front. A panel without a match says "No windows match"; Alt's release there switches to nothing. Delete and a display change keep the search; the next Alt+Tab starts without one.
- The switcher still closes at Alt's release: the thumb holds Alt, so both hands' fingers can type. **Replaced the same day** (entry above): it stays open once typing started, from To do 14 step C on.
- Decided by: the owner ("go with your suggestions", 2026-12-11; Claude's suggestions).
- Rejected: the switcher staying open after Alt's release once typing started (keys would be swallowed without Alt held, which removes the safety net that a lost Alt ends the switch within 0.5 s; it needs a new one and its own review, and overlaps the Later item Ctrl+Alt+Tab; a to-do of its own if typing with Alt held is awkward); selecting the first match always (with the window in front matching, releasing Alt would change nothing); matching the program's file name (each window's process would have to be read); remembering the search at the next Alt+Tab.

## 2026-12-10: A settings window beside the menu, opened by its "Settings..." item (To do 12)
- "Settings..." at the top of the tray menu opens "OmniTab settings": the display mode, the active monitor (greyed out with Every monitor), the window filter, the Look's Background and Colours, and Start with Windows, each with a short line saying what it does. Pause and Exit stay in the menu only. A change is used and saved at once, through the menu's own code; there's no OK or Cancel. The menu keeps every item; a change in either shows in the other.
- One window at a time (Settings... again brings it to the front), centred on the mouse's monitor (WPF's CenterScreen), a fixed size, in the taskbar and Alt+Tab like any window; Esc or the close button closes it. Its colours follow the Look's Colours, as the menu's do; its controls are WPF's own Windows 11 (Fluent) style, put in the window's resources (docs/research/tray-menu.md).
- Reason: the owner wanted a window for the settings (2026-12-06). The menu's dated look, one of the three reasons in the to-do, was fixed by To do 7 step B; what the window adds is a line on each setting, and room for later settings.
- Decided by: the owner took Claude's suggestions (2026-12-10).
- Rejected: OK and Cancel (the menu applies at once too); the Look only in the window, to shorten the menu (nothing that works changes this way); Pause in the window (it isn't saved); WPF's ThemeMode (still experimental in .NET 10, warning WPF0001, which fails the build); a second start of OmniTab opening the window in the running copy (a message between the two copies; not asked for).

## 2026-12-10: The hook's harmless key press at an Alt+Tab is sent from the thread pool, never inside the hook's callback (To do 13 step D)
- The hook queues the press to a thread-pool thread and returns at once. That thread times it from the Tab (its wait for a thread included) and reads Alt's state when SendInput returns; the app logs it as its own line when it took 200 ms or more, or when Alt was up by then. Replaces the note on the switch's line (step C).
- Reason: SendInput waits for every program's keyboard hook; inside OmniTab's callback it took 799 and 861 ms right after plug-ins (the switch's own press once 1,248 ms), close to Windows' 1 s limit, past which Tab reaches Windows and Windows may remove the hook.
- Drawback, accepted: at a slow moment the press may come after Alt's release, so the program in front may show its menu key letters once (Notepad); the log line says "Alt was up when it returned".
- Decided by: the owner ("yes" to step D, then "go with your suggestions"; Claude's suggestions).
- Rejected: a dedicated sender thread (about 25 more lines; it only helps a PC short of CPU); skipping a press while the last one is still being sent (the presses are harmless; OmniTab uses the thread pool for nothing else).

## 2026-12-10: Every switch waits up to 200 ms after Windows' first yes, and ends there if no window is in front (To do 13 step C)
- Replaces "other switches check once" of 2026-12-07: the first SetForegroundWindow that says yes waits for its window, checking every 5 ms for up to 200 ms, for every switch, also when that yes comes only after a refusal and the harmless key. If then no window is in front, the window's program hasn't taken the front yet: the switch ends ("said yes, but no window was in front after 200 ms"), without the harmless key or AttachThreadInput, and the window goes first in the MRU order. With another window in front the fallbacks run as before.
- Also: the hook's own harmless key press at each Alt+Tab is timed, and logged on the switch's line from 200 ms on. Only measured, not fixed: none seen.
- Reason: Windows said yes in all 20 switches of the owner's log, yet the check right after the yes failed in 9, so the harmless key ran; once, right after a monitor was plugged in, that press took 1,248 ms and held up the next Alt+Tab (docs/research/alt-tab.md).
- Decided by: the owner ("go with your suggestions"; Claude's suggestions).
- Rejected: ending every switch after a yes, also with another window in front (simpler, but OmniTab would no longer take the front back from a program that took it meanwhile); finding which program's keyboard hook makes SendInput slow (several replugs with programs closed one by one, and the fix avoids the press in every switch seen); leaving the MRU order to Windows' event for a window not yet in front (a quick next Alt+Tab would still list the old window first; a hung window then goes first, rare); sending the hook's press from another thread now (no case seen then; seen in the owner's test the same evening, 799 and 861 ms, so it's To do 13 step D, the owner 2026-12-10).

## 2026-12-09: A spare hidden panel for a new monitor, and an open switcher stays open through a display change that changes nothing for it (To do 13 step B)
- A spare panel is made at start, hidden, the way every new panel starts (at the primary monitor's corner, never shown), titled "OmniTab spare panel". A monitor plugged in takes it instead of a window made then; it gets the title "OmniTab switcher" and moves to its monitor. One spare: with two monitors plugged in at once, the second panel is made as before. A new spare is made 10 s after the last display or work-area change, while the switcher is closed (else the timer goes on); 2 s in the GUI test's copy, so the test sees it. The log gives the spare's making time, so it shows when making a window is quick again after a plug-in.
- A display change while the switcher is open (and not already waiting to show again) reads the monitors: exactly the ones the switcher has (work areas too) leaves it open; any difference hides it and shows it again 300 ms later, as before.
- The GUI test's copy takes a test-only message, a display change at which every monitor counts as new: its fake WM_DISPLAYCHANGE leaves the monitors as they are, so without it the hide-and-show-again path and the spare's use would have no test.
- Reason: To do 13 step A's measurement: right after a cable plug-in, making one panel took about 1 s, almost all in its window handle (8 to 12 ms otherwise), and WM_DISPLAYCHANGE came just after the Alt+Tab had made the new panel, so the switcher hid and showed again on the same monitors; the panels showed about 3.4 s after the key press. Estimated with both: about 1.5 s; the rest is Windows and other programs being slow then.
- Known risk: if making a window after a plug-in is slow once (whenever it happens) rather than for a while, making the new spare takes about 1 s then too, and an Alt+Tab pressed in that second waits. The log will tell. **Measured 2026-12-09 (one plug-in):** the new spare, 12 s after the plug-in, took 5 ms, so making a window is slow only for a while (docs/research/overlay.md).
- Left as is (the owner, 2026-12-10, after the plug-in test): a monitor plugged in again within about 10 s of the last change finds no spare, as every change restarts the spare's wait; the panel is then made as before (296 ms in that test). Only a quick unplug and replug does that.
- Decided by: the owner ("go with your suggestions", 2026-12-09); Claude's suggestions.
- Rejected: making the new spare right after one was used, or at the 1 s reread (making a panel 1 s after the change still took 977 ms); keeping a gone monitor's panel as the spare (it was shown at another monitor's scale, so it wouldn't start as a new panel does); several spares (one monitor is plugged in at a time here); comparing only the monitors' screens, not their work areas, for staying open (any difference keeps today's tested path); no test-only message (the hide-and-show-again path would lose its automated test).

## 2026-12-09: The log keeps how long each part of making a panel and of a switch took (To do 13 step A)
- Each new panel's log line, at start too, gives its parts' times (window, handle, styles and DWM, moved to its monitor); each switch line starts with its clock time and gives each call's time; the "Switcher shown" line gives each panel's time to show. Kept for good, as To do 11's lines were.
- Reason: right after plugging in a monitor, making one panel took about 1 s and a switch about 1.5 s, and the log didn't say which call. The owner's test then showed the panel's handle takes the time (docs/research/overlay.md). The log is capped at about 2 MB, so the extra lines cost nothing that matters.
- The display watcher stays on the app's thread. On a thread of its own it would show when Windows sends WM_DISPLAYCHANGE even while OmniTab is busy, but its changes would no longer come in order with the commands posted before them, which the GUI test relies on. The switch line's clock time narrows that moment down enough.
- Decided by: the owner ("go with your suggestions", 2026-12-09); Claude's suggestions.
- Rejected: removing the lines after the measurement (the next slow plug-in or switch would be unexplained again); the display watcher on its own thread (above).

## 2026-12-08: Only the panels whose monitor changed are made again (To do 11 step C)
- When the monitors change, a monitor with the same handle, place and scale keeps its panel; only its work area may differ, and the panel centres in the new one at the next Alt+Tab. A monitor plugged in, or with another handle, place or scale, gets a new panel; a gone monitor's panel is closed. The log names each panel kept, made or closed.
- Reason: the owner's step B test (a monitor disconnected and connected): the 1 s reread made all 4 panels before the new monitor's taskbar appeared, and the taskbar's work-area change made all 4 again at the next Alt+Tab (1,331 ms, about 2.35 s from the key press), although one monitor had changed. Keeping the others makes the taskbar's change nearly free and a plug-in cost one panel, not four.
- A kept panel needs nothing more: WPF handles a display change only app-wide (its source, checked 2026-12-08), Windows rescales only a window whose own monitor's scale changed, and every Alt+Tab places the panel again in pixels (docs/research/overlay.md, "One panel per monitor").
- Decided by: the owner ("go with your suggestions", 2026-12-08); Claude's suggestions.
- Rejected: keeping the panel of a monitor whose only change is a new handle (see the entry below: it needs a measurement first); keeping a panel through a scale change (FitToScale might cover it, but it isn't tested and a scale change is rare); extra logging of whether Windows moved a kept panel (Prepare places it again anyway; the owner's test shows a wrong one).

## 2026-12-08: The panels are made again 1 s after a display or work-area change (To do 11, built in step B)
- With the switcher closed, OmniTab reads the monitors 1 s after the last display change (WM_DISPLAYCHANGE) or work-area change (WM_SETTINGCHANGE, SPI_SETWORKAREA), and makes the panels again if they differ, so the next Alt+Tab doesn't. With the switcher open, a display change works as before (hide, show again 300 ms later); a work-area change while it's open is still left. **Added at the review (2026-12-08):** a reread that comes due while the switcher is open waits until it closes (the timer goes on every 1 s), so a taskbar's work-area change during a switch is caught after it, not at the next Alt+Tab.
- Reason: step A's measurement (a monitor disconnected and reconnected in Display settings, twice): the first Alt+Tab after each took 204 and 240 ms, against 10 to 20 ms, and making the 4 panels again was 180 to 230 ms of it; Windows' own calls took their normal time (docs/research/overlay.md). The work-area change is included because the taskbar on a monitor just connected can change it after the display change, which would make the panels again at the next Alt+Tab anyway. An Alt+Tab within that 1 s stays as today.
- The 2,329 ms seen on 2026-12-06 after a cable plug-in is not explained by this: a real plug-in is still unmeasured, and the log keeps the split times for it.
- Decided by: the owner ("go with your suggestions", 2026-12-08); Claude's suggestions.
- Rejected: changing nothing (0.2 s once per monitor change is small, but the fix is small and low-risk, and it also moves the panels' making out of the Alt+Tab if the 2.3 s case was that); waiting for a cable plug-in first (no date); keeping a panel whose monitor only got a new handle from Windows (it would make today's case nearly free, but with the 1 s remake the work is already out of the Alt+Tab, and it would first need a measurement of whether Windows moves a hidden window when its monitor goes away).

## 2026-12-07: An X on the tile under the mouse closes its window, as Delete does (To do 9 step B)
- The tile under the mouse shows an X at the right end of its title row, red with the mouse on it. A click on it closes that tile's window the way Delete does (`App.CloseWindow`), also when the tile isn't selected; the selection keeps its window. A click elsewhere on the tile switches, as before. Press on one and release on the other: nothing.
- The title always leaves room for the X, also while it's hidden, so the text doesn't move under the mouse.
- After a window closed, the panel laid out again shows the hover where the mouse is, so the X of the tile that took the closed one's place shows at once, and a click there closes that window (as in Windows' Alt+Tab). Not at the first showing after Alt+Tab: as before, the hover waits for the mouse.
- A double-click on an X closes one window: an X click whose press comes within Windows' double-click time of the last X click's is ignored (the log says so). Otherwise the second click could land on the next tile's X.
- A tile whose title row is less than twice as wide as it is high (tall windows at the smallest thumbnails) has no X, so its title row still switches; Delete still closes it.
- Left as is (review note): a second click on the X of a window that is still asking "Save changes?" posts SC_CLOSE again, as a second Delete does.
- Decided by: the owner ("go with your suggestions", 2026-12-07); the double-click rule, the tiny tiles and the first showing came from the review.
- Rejected: the title using the full width and shortening only under the mouse (the text would jump); WPF's ClickCount for the double-click (it compares points in the window, which moves when the panel shrinks).

## 2026-12-07: Delete closes the selected window; its tile goes once the window is gone (To do 9 step A)
- Delete while the switcher shows posts WM_SYSCOMMAND / SC_CLOSE to the selected tile's window, what its title bar's X and Alt+F4 send: the program may ask first, nothing is ended by force, and a hung program can't block OmniTab. One window per press (not the key's repeats), never with Ctrl (Ctrl+Alt+Del while switching), and not before the panels show (no tile was seen selected).
- The switcher stays open. Every 50 ms while a window asked to close is still listed, OmniTab checks whether it's gone: destroyed, hidden (programs that go on in the tray) or cloaked (Store apps). Then the windows are read again and the panels laid out again on the same monitors, each keeping its selected window, or its place when that window closed (`SwitcherLists.WithWindows`). A panel left empty hides; when the last window closed, Alt's release ends the switch as with no windows.
- While switching, a window coming to the front no longer moves up the MRU order: the window Windows activates when the front window closes would move every tile. A closed window's MRU place goes to the top of its group, so a closed dialog's main window takes the dialog's tile.
- A window running as administrator: PostMessage fails with access denied (UIPI); the tile stays and the log says so.
- Decided by: the owner ("go with your suggestions", 2026-12-07); Claude's suggestions, with the MRU rules and Delete-before-showing added after the review.
- Rejected: a WinEvent destroy hook (doesn't see hidden or cloaked windows); WM_CLOSE sent directly (the X sends SC_CLOSE, which programs may handle themselves); ending the process; Delete's auto-repeat (a held key would close a row of windows); laying out again with Open (in active-monitor mode the panel would jump to the mouse's monitor).
- Known gaps, no case seen (review notes): a window that hides only for a moment while closing counts as gone, and has no tile until the next Alt+Tab; a display change while a close waits puts the selection back to its start.

## 2026-12-07: A switch to a minimized window waits once, up to 200 ms, for it to come to the front (To do 10)
- Only for a window whose restore was started: the first SetForegroundWindow that says yes is followed by a check every 5 ms, for up to 200 ms, before the next way is tried. Other switches check once, as before.
- Reason: while the restore runs no window is in front for 10 to 12 ms (measured, docs/research/gui-testing.md), so the check right after SetForegroundWindow logged the switch as FAILED or reached for AttachThreadInput, and skipped the MRU update.
- Decided by: the owner ("go with your suggestions"; Claude's suggestion, 200 ms).
- Replaced in part on 2026-12-10 (above): the wait is now for every switch.
- Rejected: a wait after every way (a window that never comes would cost one wait per way); a longer limit (no restore near 200 ms measured; the owner's log shows one if it happens); the GUI test accepting AttachThreadInput for this click (the log line is the point of the to-do; a run disturbed by the owner's work fails and is run again).

## 2026-12-07: Only the last Alt key's release ends a switch (To do 8)
- Releasing one Alt key while the other is still held doesn't switch; the release of the last one does. `KeyRules` decides it from its own set of Alt keys the hook saw go down, which the timer's Alt check already empties whenever Windows says Alt is up.
- With the Korean layout in front, Right Alt is the Hangul key, not Alt (docs/research/alt-tab.md); while switching it's swallowed like any other key. Nothing special is done for it.
- Reason: one condition in plain code, unit-tested, no change in the hook.
- Decided by: the owner ("go with your suggestions"; Claude's suggestion).
- Rejected: the to-do's first design, the hook asking Windows (GetAsyncKeyState) whether the other Alt is down and passing that as `AltDown` (written before `KeyRules` kept the set; it changes what `AltDown` means for Alt keys and puts the rule where unit tests can't reach). Its one advantage: no stale entry after an Alt release the hook missed (Ctrl+Alt+Del, a UAC prompt). The Alt check forgets such a release only once it finds both Alt keys up, so if the other Alt goes down within 0.5 s and stays down through each check, a switch made with it ends by the check's cancel instead of switching, until both Alt keys are up at a check (found by the review; no case seen). Accepted: rare, and the keyboard rules still hold.

## 2026-12-06: The README installs by building the exe, and its picture is the GUI test's screenshot (To do 7 step D)
- Install: build `publish\OmniTab.exe` from the repo with the .NET 10 SDK, copy it to a folder where it stays; `dotnet run` only to try it. No download until a release (the repo is private). The README says "clone this repo" without the URL, which holds the login. **Replaced 2026-12-12** (entry of that date): the README installs from the latest release; building stays as a short part.
- Picture: docs/images/switcher.png, the GUI test's `switcher` screenshot (one panel of the test's plain windows), until the owner takes a whole-desktop one (done 2026-12-12: docs/images/desktop.png).
- Uninstall in the README itself: untick Start with Windows, Exit, delete the exe, then one PowerShell line for `%APPDATA%\OmniTab`, `%LOCALAPPDATA%\OmniTab` and `%TEMP%\.net\OmniTab`.
- Reason: the spec asks for install and uninstall in the README; the screenshot shows nothing of the owner's and can be taken again.
- Decided by: the owner ("go with your suggestions"; Claude's suggestions).
- Rejected: a screenshot of the owner's own desktop now (their windows in the picture); uninstall steps in docs/guide.md only (the spec names the README); a sentence about the "access denied" error of a second running copy (an edge case for a visitor with one copy).

## 2026-12-06: OmniTab's icon is the tray's drawing, now in two .ico files; the publish profile makes one compressed 69.5 MB exe in publish\ (To do 7 step C)
- Icon: the tray's design until now (three white tiles on a blue rounded square, grey while paused), drawn by tools/make-icons.ps1 into src/OmniTab/OmniTab.ico and OmniTab-paused.ico, at every size from 16 to 256 px, each on whole pixels. OmniTab.ico is the exe's icon; the tray loads both from the program instead of drawing them in code. Tiles get rounded corners from 48 px on.
- Publish: `dotnet publish src/OmniTab -p:PublishProfile=win-x64` makes `publish\OmniTab.exe`: self-contained, single file with WPF's native libraries inside (unpacked to `%TEMP%\.net\OmniTab` at the first start), compressed, .NET's messages in English only, debug info inside the dlls, no trimming. 69.5 MB; starts in about 0.75 s (measurements: docs/research/build-setup.md).
- The everyday copy runs from `publish\`, with Start with Windows pointed at it; Exit it before publishing again. Builds and the GUI test then no longer clash with it.
- No version number yet: the exe carries the commit it was built from (Details: "1.0.0+<commit>"), and the log's start line prints it. **Replaced 2026-12-12** (entry of that date): version numbers from 0.1.0, the first release.
- Reason: the owner knows the tray icon already and it reads as a switcher; one script keeps the two icons and every size from one drawing. Compression halves the file for 0.2 s at start; English only saves 6 MB.
- Decided by: the owner ("go with your suggestions"; Claude's suggestions).
- Rejected: a new icon design (not asked for); the icon drawn in code for the tray and a file for the exe (two copies of one drawing); an uncompressed exe (173 MB); native libraries beside the exe (6 files instead of one); a hand-kept version number (says nothing the commit doesn't, while only the owner runs it; one when someone else gets the exe); the everyday copy in `%LOCALAPPDATA%\Programs\OmniTab` (one more place to know).

## 2026-12-06: The tray menu is a WPF menu in a Windows 11 style of OmniTab's own; its colours follow the Look submenu (To do 7 step B)
- The tray menu is a WPF `ContextMenu` with OmniTab's own style, made like WPF's Windows 11 (Fluent) style: rounded corners, a shadow, Windows 11's dark and light menu colours, a rounded highlight, Windows 11's tick and chevron, rows and text of Windows 11's size (so about 1.5 times as tall as WinForms' menu; it can be made more compact). Same items, ticks and staying open after a click as before. A left or right click on the icon opens it at the mouse. Solid, not blurred, whatever the panels' Background. WinForms remains only for the icon itself.
- Its colours follow the Look submenu's Colours: Follow Windows (the default) is the taskbar's mode; a click on Dark or Light recolours the open menu at once.
- OmniTab's icon (tray and exe) moves to step C, with the publish profile, so this step is one thing to test.
- Reason: the owner wants the menu to look better (2026-12-06). The probe in docs/research/tray-menu.md showed WPF's own Windows 11 style is close but has uneven rows, a misaligned "Look" and boxed ticks.
- Decided by: the owner accepted Claude's suggestions.
- Rejected: WPF's Fluent style as it is (the flaws above); a restyled WinForms `ContextMenuStrip` (every part drawn by hand, and WinForms sizes menus wrongly on monitors with other scaling); a native Windows menu (closes after each pick, and dark mode only through undocumented calls); the menu always in Windows' mode, whatever the setting; a blurred menu (not tried).

## 2026-12-06: A left-click on the tray icon opens the menu too (To do 7 step B)
- A left-click opens the same menu as a right-click, from To do 7 step B (the tray menu).
- Reason: the owner, after testing To do 7 step A: "also left click should open up the menu as well".
- Decided by: the owner.
- Rejected: left-click doing nothing (To do 6); left-click opening a settings window (To do 12's suggestion: if To do 12 is built, its window opens from a "Settings..." item in the menu instead).

## 2026-12-06: The panels stay 90 % dark by default; blurred, solid and light are settings in a Look submenu (To do 7 step A)
- The switcher's panels keep their look by default: 90 % see-through, dark while Windows' mode is dark (as on the owner's PC; light when it's light). Two new settings, in a "Look" submenu of the tray menu and in settings.json: the background (See-through, the default; Blurred; Solid) and the colours (Follow Windows, the default, which follows Windows' mode, the taskbar's; Dark; Light).
- Blurred is Windows' own acrylic (DWMSBT_TRANSIENTWINDOW). It shows on the never-active panel when the panel is sent WM_NCACTIVATE (TRUE) before it shows (measured: docs/research/overlay.md).
- Reason: the owner, on Claude's plan to replace the look with blur and light mode: "i think the panels are actually fine, but lets add those other options as something we can change in settings". A submenu because these are set once and rarely changed, so the second click costs little and the main menu stays short (14 rows instead of about 24).
- Decided by: the owner (the settings, the submenu); the blur method and following the taskbar's mode were Claude's suggestions, which the owner accepted.
- Rejected: replacing the 90 % dark look with blur (Claude's first plan); the settings flat in the menu (about 24 rows); only in settings.json until a settings window (To do 12); the undocumented SetWindowCompositionAttribute (a fainter blur, and not needed); Mica (it shows the wallpaper, not what's behind); following the app mode instead of the taskbar's (Windows' own Alt+Tab likely follows the taskbar's, not checked).

## 2026-12-06: The tray menu stays open after a click (To do 6 step C)
- A click on an item, left or right, picks it and keeps the menu open with its ticks shown again, so several settings change in one go. Esc, a click elsewhere or Exit closes it. Enter on an item should do the same (the same close reason; not tried).
- Reason: the owner, testing step C: "I don't like how if i right click an option it closes the window". WinForms' menu picks an item with the right button too, and closes: the log showed a right-click turning Start with Windows off.
- Decided by: the owner chose it from three options.
- Rejected: a right-click doing nothing (Claude's suggestion: a stray right-click can't change a setting); a right-click that picks and stays open while a left-click closes.
- For To do 7 (the look): a native Windows menu (TrackPopupMenu) would look most like Windows 11's own, but as far as known it always closes after a pick (not tried); a restyled ContextMenuStrip or a WPF menu can stay open.

## 2026-12-06: Pause is a ticked item and also drops the hook's late commands; Start with Windows follows Task Manager (To do 6 step C)
- "Pause OmniTab" is ticked while paused; the icon is grey and its tooltip says "OmniTab (paused)". A click on it pauses or goes on.
- Paused, OmniTab ignores every switcher command, also one the hook posted just before it was removed: otherwise an Alt+Tab in that moment would open a switcher with no hook left to close it. An open switcher closes without a switch. In the GUI test's copy, which has no hook, the same code ignores the test's commands, so the test checks that Alt+Tab shows nothing while paused.
- Going on installs a new hook; if that fails (never seen), OmniTab stays paused and says so in the log.
- Left as they are (the review; no case seen): a Pause clicked while Alt+Tab is held and Tab still down lets Tab's release reach the window in front without its press (Alt is never swallowed, so it can't stick); going on while Alt is held makes the new hook's Alt check reinstall it once, with the usual log line.
- Start with Windows: the tick is on when the Run value named OmniTab is this exe in quotes and Task Manager's Startup apps hasn't turned it off (an odd first byte in its StartupApproved value). A click deletes that value, ticked or not, so the menu wins over Task Manager; a value for another copy counts as off, and a tick points it here. A registry error is logged; the tick shows what Windows has. Format and sources: docs/research/startup-apps.md.
- Reason: Task Manager turns an entry off without touching the Run value, so a tick read only from the Run key would stay on (the rule comes from the owner's other project, measured there on this PC).
- Decided by: the owner accepted Claude's suggestions (To do 6 step C planning).
- Rejected: "Resume OmniTab" as the item's text while paused (every other item is a tick); Pause in the test copy doing nothing (the test couldn't check it); writing Task Manager's own "on" (02 and zeros) at a tick (no value counts as on).

## 2026-12-06: A menu click checks the settings file before it saves; one settings.broken.json (To do 6 step B)
- Each save first reads settings.json as it is then. A broken file (no settings in it, e.g. a hand edit with a typo) is moved to settings.broken.json, in place of an older one, and then the new file is written (settings.json.tmp, moved over). A file that can't be read at all (another program holds it) isn't replaced: the click still changes the setting, and the skipped save is logged. A valid file is written over, so a hand edit made while OmniTab runs is lost at the next click, comments included (as decided before: a hand edit needs Exit and a new start).
- Replaces part of the entry below ("The tray menu, Pause and Start with Windows"): "a file that was broken when read" becomes "a file that is broken when saved", which also covers one broken while OmniTab runs.
- The file's code is in OmniTab.Core (SettingsFile), so unit tests run it in temporary folders.
- Reason: no hand edit is lost to a typo, and nothing piles up; one extra read per click.
- Decided by: the owner accepted Claude's suggestions (To do 6 step B planning).
- Rejected: checking only at start (misses a file broken later); numbered broken copies (they pile up, and the newest is the one that matters).

## 2026-12-06: A tray program without a console; its lines go to a log file (To do 6)
- OmniTab becomes a WinExe with a tray icon. What its console showed goes, unchanged, to `%LOCALAPPDATA%\OmniTab\omnitab.log` (window titles included). Each start moves the last log to omnitab.old.log, and so does a log past 1 MB, so the two stay near 2 MB. Written on the app's thread, never by the keyboard hook. The GUI test's copy keeps writing to its redirected output.
- The console commands go with the console: `reload` (a hand-edited settings file needs Exit and a new start), and the test commands `unhook` and `stall`, so the hook's reinstall can no longer be tried by hand. Its code doesn't change in To do 6.
- Reason: the console's lines are what To dos 8, 10 and 11 measure with; a log keeps them without a window.
- Decided by: the owner accepted Claude's suggestions (To do 6 planning).
- Rejected: only failures in the log (To dos 8, 10, 11 need the normal lines too); keeping `unhook` and `stall` somewhere else (no place without a console, and the code they test isn't changed).

## 2026-12-06: A second start shows a message box (To do 6)
- Starting OmniTab while it runs shows "OmniTab is already running" in a message box, and the second copy exits.
- Reason: always seen, one line of code.
- Decided by: the owner accepted Claude's suggestion (To do 6 planning).
- Rejected: a tray notification (the to-do's first suggestion): the second copy has no icon, so it would have to tell the running copy to show it (a message between the two, ~30 lines), and Windows' Do not disturb hides it.

## 2026-12-06: The tray menu, Pause and Start with Windows (To do 6)
- A flat menu, one click per setting: "Show the switcher on" (Every monitor / The active monitor only), "Active monitor" (The mouse's monitor / The front window's monitor; greyed out with Every monitor), "Each monitor shows only its own windows", Start with Windows, Pause OmniTab, Exit. Right-click opens it; left-click does nothing (**changed 2026-12-06:** left-click opens it too, from To do 7 step B). Ticks are read again each time it opens.
- Each click saves settings.json: a temporary file first, then swapped in. A file that was broken when read is first kept as settings.broken.json, so a hand edit with a typo isn't lost.
- Pause removes the hook completely and lasts until Exit; it isn't saved. The window order is still kept while paused.
- Start with Windows points the Run key at the running exe, also a build's. While a copy from the build folder runs, nothing can build OmniTab (the folder is locked), so for daily use it's meant for To do 7's published copy.
- An icon drawn in code until To do 7 (grey while paused).
- Decided by: the owner accepted Claude's suggestions (To do 6 planning).
- Rejected: submenus (two clicks per setting); a pause kept after a restart.

## 2026-12-06: The GUI test's copy has the menu without an icon, and settings and a Run key of its own (To do 6)
- The test copy shows no tray icon. It has the same menu; the test clicks its items with a posted message. It reads and writes its own settings file in `%TEMP%\omnitab-gui`, and its Start with Windows uses `HKCU\Software\OmniTab-gui-test` instead of Windows' key, so the test can change a setting, restart its copy and find it. It never reads or writes the owner's file or Run key.
- Replaces part of 2026-12-03 ("The GUI test's copy never reads it"): it still never reads the owner's file.
- Reason: a second icon by the clock during each test run would confuse, and Windows would remember it; the menu's code is tested without it.
- Decided by: the owner accepted Claude's suggestions (To do 6 planning).
- Rejected: opening the real menu in the test and reading it with UI Automation (a menu needs the front and closes at the owner's next click).

## 2026-12-06: A display change hides an open switcher, which shows again 300 ms later on the new monitors
- When Windows sends WM_DISPLAYCHANGE (a monitor plugged in or out, another resolution, another primary) while the switcher is open or waiting its 100 ms to show, the panels hide at once. The switch goes on: the hook keeps switching, the keys still move the selection, and Alt's release (switch to the selected window) or Esc ends it as usual. 300 ms after the first change OmniTab reads the windows and monitors again, makes the panels again if the monitors differ, and shows them, each panel with a window that was selected before if it lists one (the mouse's panel's choice first). A change after that hides it again.
- Reason: the open panels may be on a monitor that's gone or laid out for the old layout. The owner expected to see the windows again without pressing Tab. The 300 ms is a guess for Windows to finish changing the monitors (it can take more than one step); more changes meanwhile don't make it longer (from the review), so the panels are never hidden long while keys are swallowed.
- Only WM_DISPLAYCHANGE: a scale or taskbar (work area) change while the switcher is open leaves it as it is. Changing either needs the Settings app while Alt is held; no case seen.
- Left (no case seen): a selected window closed during the 300 ms falls back to the panel's start, also after Alt+Shift+Tab.
- Decided by: the owner, after testing the first version ("you should still see all the windows without needing to press tab"; option 1 of 3, To do 5 step D).
- Rejected: closing the switcher and ending the hook's switch as after a click (built first and tested: the owner had to press Tab again); showing it again at once and starting fresh (loses the selection, and reads the monitors while Windows may still be changing them: on the owner's plug-in they changed twice about a second apart); waiting until the monitors were still for 300 ms (no upper limit while changes keep coming); listening on the panels' own windows (one message per panel, and they're made again) or SystemEvents.DisplaySettingsChanged (the GUI test can't reach its window): a hidden window of OmniTab's own takes the message instead.

## 2026-12-04: The owner's notification popups go under the switcher by themselves; OmniTab stays a normal window
- The owner's notification hook puts a new popup just below the switcher's panels while they show, finding them by their title "OmniTab switcher". OmniTab doesn't change: its panels stay normal always-on-top windows, and they keep that title.
- Reason: what covered the switcher were the hook's popups shown while Alt was held (measured; docs/research/overlay.md). One SetWindowPos in the hook fixes that; nothing in OmniTab can, short of UI Access.
- Decided by: the owner ("maybe it's better to change the notification tool instead"), after Claude measured the cause.
- Rejected: UI Access for OmniTab (a higher z-order band, so above Windows' toast banners too). It needs a code-signing certificate this PC trusts and a copy in Program Files, for a case the hook fix already covers. Briefly written as To do 11 and dropped before it was committed, so number 11 was still free (used since 2026-12-06 for another to-do).

## 2026-12-03: The display modes are read from the settings file from To do 5 on
- OmniTab reads `%APPDATA%\OmniTab\settings.json` at start, and again at the console command `reload`: `{ "monitors": "all" | "active", "activeMonitor": "cursor" | "foreground", "onlyWindowsOnThisMonitor": false }`. A missing or broken file means the defaults: all monitors, all windows. To do 6 adds writing it and the tray menu. The GUI test's copy never reads it; the test gives it its mode.
- Reason: the modes need a way to be chosen before the tray menu, and the file is what To do 6 builds on.
- Decided by: the owner accepted Claude's suggestion (To do 5 planning).
- Rejected: console commands such as `mode active` (quicker to type, but thrown away in To do 6).

## 2026-12-03: How the modes behave (To do 5)
- Every panel is centred on its own monitor, at most 90 % of its work area, laid out for its own scale. A click on any panel's tile switches.
- Window filter on: each monitor's panel lists its own windows. The selection is on the mouse's monitor and moves with the mouse while Alt is held; each monitor keeps its own selection for that switch, starting on its most recent window (the one before the window in front, if that's there). The other panels show no selection. A monitor without windows says "No windows on this monitor"; releasing Alt there does nothing. A quick Alt+Tab goes to the previous window on the mouse's monitor.
- Up and Down follow the rows of the panel on the mouse's monitor, or of the only panel.
- Active monitor only: the panel stays where it opened when the mouse moves to another monitor. "Foreground" means the monitor of the window in front; when that has no tile (the desktop, the taskbar), the mouse's monitor.
- Cost: with the filter on, a quick Alt+Tab no longer flips between the last two windows when they are on different monitors.
- Decided by: the owner accepted Claude's suggestions (To do 5 planning).
- Rejected: moving the active-only panel with the mouse (it would be built again in the middle of a switch).

## 2026-12-03: Screenshots over a backdrop of the test's on the primary monitor
- `dotnet run --project src/GuiTest -- screenshots` puts a light backdrop of the test's (topmost, never takes the front) over the primary monitor's work area, with the test's windows behind it, and saves the panel with a margin. It saves only when the panel lies over the backdrop.
- Reason: the panel is see-through, so without the backdrop the owner's windows would show in the pictures; and the test's windows must be on a monitor, as off-screen windows aren't painted (docs/research/gui-testing.md). The owner's windows on that monitor are hidden for about 3 s; the window in front keeps the keyboard.
- Decided by: the owner ("go with your suggestions", To do 4 step C).
- Rejected: a backdrop only behind the panel (the test's windows would show over the owner's); off-screen test windows (white thumbnails); a picture of the panel's own content with PrintWindow (no DWM thumbnails, no see-through; not tried).

## 2026-12-03: The GUI test clicks with a message; the test copy's panel ignores the mouse
- The GUI test clicks a tile by posting `WM_APP + 2` with the tile's place to the test copy's command window, which raises the same `TileClicked` as a real click. The test copy's panel ignores the real mouse (its canvas isn't hit-test visible), so the owner's clicks during a run pick nothing.
- Reason: mouse messages posted to the WPF panel reached it only depending on where the real cursor was: 2 of 4 probe runs went wrong (one picked the wrong tile, one never arrived; docs/research/gui-testing.md). A real click (SendInput) would move the owner's mouse.
- Cost: the GUI test doesn't cover finding the tile under the mouse or pairing a press with its release; the owner's hand test does.
- Decided by: Claude, as the fallback in the plan the owner accepted (To do 4 step B).
- Rejected: posted mouse messages (above), with a mark in wParam that the test copy's panel would let through while it dropped the real mouse's (moot once posted clicks were out); a click-through panel in the test copy (needs a layered window, rejected for the look on 2026-12-02).

## 2026-12-03: The GUI test's copy of OmniTab lists only the test's own windows
- The GUI test starts OmniTab with `--gui-test PID`: its own one-copy lock, no keyboard hook, commands posted to a hidden message-only window, and only the test process's windows get tiles. The test's windows are off-screen, so they cover nothing; picking a window (step B) brings one of the test's own to the front, and the test gives the front back after each switch.
- Reason: the test knows every tile, can never switch to one of the owner's windows, and runs beside the owner's OmniTab. The real switch is the main path, so it is tested, not faked.
- Cost: the filtering of real windows isn't in the GUI test (the unit tests cover its rules; the owner's own use covers the rest). Off-screen windows aren't painted (docs/research/gui-testing.md), so the screenshots put them on a monitor.
- Decided by: the owner accepted Claude's suggestions (To do 4 planning).
- Rejected: the owner's windows as switch targets (the test could switch to them, and their titles would land in the output); test windows on the primary monitor during the GUI test (they'd cover the owner's work); a switch faked in test mode (the main path untested); `--settings PATH` now (OmniTab has no settings file until To do 6).

## 2026-12-03: While switching, every key but the modifiers is swallowed
- While OmniTab's switcher is open, the hook swallows every key except Alt, Shift, Ctrl and the Windows keys, each from its press to its release. So Alt+F4 or Alt+letters no longer act on the window behind the panel, as in Windows' own switcher. Replaces the 2026-12-02 decision below.
- Why the modifiers pass: OmniTab reads Shift and Ctrl from Windows' key state, and a modifier still held when the switch ends must work in the next shortcut (Ctrl+C right after switching).
- Why it's safe: the switching state ends with Alt's release, or within half a second by the timer's Alt check if the hook missed it, and Esc always ends it. So keys can only be swallowed while Alt is held. **Changed 2026-12-11** (To do 14 step C): once a character was typed, keys stay swallowed without Alt until Esc, Enter, a click on a tile or another window coming to the front (the entry of that date).
- Cost: shortcuts pressed during a switch (Alt+F4, Alt+Space) do nothing, and neither do the lock, media and volume keys.
- Decided by: the owner accepted Claude's suggestion (To do 3, step D).
- Rejected: keeping only Tab, the arrows and Esc swallowed (the keys acted on a window hidden behind the panel); also passing Print Screen (with Alt held it captures the window in front, not the panel).

## 2026-12-02: The overlay is a normal window with an extended DWM frame
- The overlay is semi-transparent dark (90 % #202020): a normal WPF window whose DWM frame is extended over the whole window, with a transparent WPF background. 80 % was tried first: white text behind it showed through clearly enough to distract.
- Reason: in the test of window types (docs/research/overlay.md), all three candidates showed live thumbnails and rounded corners, so the opaque fallback isn't needed. Of the two see-through types, this one keeps DWM's own drawing, which To do 7's acrylic or Mica needs. A layered window doesn't, and it copies every frame through the CPU (general knowledge, not measured).
- Decided by: Claude, within the owner's decision of 2026-12-02 below (To do 3, step B).
- Rejected: WPF's AllowsTransparency (the layered window above); opaque dark (not needed).

## 2026-12-02: A console program until To do 6, not To do 3
- OmniTab keeps its console until the tray icon exists (To do 6); then it becomes a WinExe. The test commands `unhook` and `stall` stay until then.
- Reason: without a console and before the tray icon, nothing shows that OmniTab runs and only Stop-Process ends it; the console also shows, live, which way each switch worked (To do 3), without a log file.
- Decided by: the owner accepted Claude's suggestion (To do 3 planning).
- Rejected: WinExe in To do 3 (the earlier plan, below) with a log file for the console's lines.

## 2026-12-02: Up and Down move by row in the switcher's grid
- With the overlay's rows of tiles, Up and Down go to the tile above or below, as in Windows 11; Left, Right and Tab go back and forward.
- Reason: To do 2 made Up = back and Down = forward only because there was no grid yet.
- Decided by: the owner accepted Claude's suggestion (To do 3 planning; built in step D).

## 2026-12-02: An opaque dark overlay if only that shows thumbnails
- If the test of the three window types (To do 3, step B) shows live thumbnails only on an opaque window, the overlay is opaque dark for now, and see-through is tried again with acrylic or Mica in To do 7.
- Reason: live thumbnails matter more than the see-through background.
- Decided by: the owner accepted Claude's suggestion (To do 3 planning).

## 2026-12-02: OmniTab's switcher opens only on an Alt press its hook saw
- Alt+Tab opens OmniTab's switcher only if the hook saw that Alt go down; otherwise Tab goes on to Windows until Alt is released and pressed again.
- Reason: the hook is installed again while Alt is held (that's how a removed hook is noticed), when Windows' own switcher is likely open; without this rule the next Tab would open OmniTab's too, and from To do 3 on both would switch. Also covers Alt pressed in a window running as administrator, where Windows' switcher opens and then the hook sees the next Tabs.
- Cost: OmniTab started while Alt is held leaves that Alt+Tab to Windows.
- Decided by: the owner accepted Claude's suggestion (To do 2, step C).
- Rejected: opening on any Tab that Windows reports with Alt down (two switchers after a reinstall).

## 2026-12-02: Each key goes one way from its press to its release
- The hook either swallows a key from its press to its release (its repeats included) or passes all of it on; the first press decides. Alt is always passed on. So a key held since before the switcher opened keeps reaching the program in front and doesn't move the selection, and a swallowed key (Esc, Tab) stays swallowed while held after the switcher closed.
- Reason: if Windows sees a press without its release, the key stays down in Windows; if a program sees a release or repeat without the press, it may act on it (e.g. an Esc that closes a dialog). Found by the code review of To do 2, step B.
- Cost: a release the hook never sees (lock screen) makes the key's next press go the same way once. **Changed 2026-12-26** (issue #22): only within 2 s, and the release of a key Windows reports as down is passed on (the entry of that date).
- Decided by: Claude, after the review; told to the owner.
- Rejected: deciding each press on its own (the first version), which left a held arrow key stuck down in Windows.

## 2026-12-02: A removed hook is noticed by a missed Alt, not by reinstalling on a timer
- How: twice a second OmniTab checks whether Alt is down while the hook hasn't seen Alt go down; then it reinstalls the hook.
- Reason: Microsoft says a program can't know that its hook was removed (docs/research/alt-tab.md). Each reinstall puts OmniTab's hook ahead of other programs' hooks, such as a full-screen Remote Desktop or a virtual machine, so it should only happen when the hook is really gone.
- Cost: the first Alt+Tab after a removal may still open Windows' switcher.
- Decided by: the owner accepted Claude's suggestion.
- Rejected: reinstalling on a timer while not switching (the to-do's first idea).

## 2026-12-02: While switching, other keys still reach the program in front
- Replaced 2026-12-03 by "While switching, every key but the modifiers is swallowed" (above).
- Only Tab, the arrows and Esc are swallowed while switching. So Alt+F4 in the middle of a switch closes the window in front, unlike in Windows' switcher.
- Reason: every key the hook swallows is one more way to leave the keyboard dead if OmniTab gets stuck. Looked at again in To do 3, when the overlay exists.
- Decided by: the owner accepted Claude's suggestion.
- Rejected: swallowing every key while switching.

## 2026-12-02: One tile per group of owned windows, and only this virtual desktop's windows
- A window and the windows it owns (dialogs, tool panels) get one tile: the root owner's last active pop-up if it's shown and has a title, else the root owner. A window with WS_EX_APPWINDOW is a group of its own. Windows on other virtual desktops are left out, as Windows does by default (DWM reports them as cloaked).
- Reason: Raymond Chen's rule for Windows' list (docs/research/alt-tab.md). Whether Windows 11 still does this is checked by the owner in To do 2, step A.
- Decided by: the owner accepted Claude's suggestion.
- Rejected: only windows without an owner (the taskbar's rule): it would drop a window whose owner is hidden, which Raymond's rule keeps.

## 2026-12-01: The repo's own nuget.config, with only nuget.org
- Reason: the PC had no package source at all, so MSTest couldn't be downloaded. A file in the repo works for anyone who clones it and leaves the PC's settings alone.
- Decided by: the owner accepted Claude's suggestion.
- Rejected: adding nuget.org to the PC's NuGet settings (changes every project on it).

## 2026-12-01: The manifest sets PerMonitorV2, and WinForms' warning WFO0003 is off in the app project
- Reason: WinForms warns about a DPI setting in the manifest, which fails the build. Its own setting built, but the WPF app was then not PerMonitorV2 (measured: docs/research/build-setup.md).
- Decided by: the owner accepted Claude's suggestion.
- Rejected: `ApplicationHighDpiMode` (doesn't work here).

## 2026-12-01: The single-instance lock comes in To do 2
- Reason: two copies with a keyboard hook each would be confusing to test.
- Decided by: the owner accepted Claude's suggestion.
- Rejected: To do 1 (nothing runs long enough to lock), To do 6 (after the hook).

## 2026-12-01: NuGet's security warnings don't fail the build
- Reason: with warnings as errors, a build from a fresh restore fails when nuget.org's security data can't be reached (NU1900, tested), and would also fail when a test-only package gets a security notice (NU1901-NU1904, not tested). They stay visible as warnings.
- Decided by: Claude, after the code review of To do 1; told to the owner.
- Rejected: leaving them as errors (a build that breaks with no code change); switching the check off (hides real notices).

## 2026-12-01: The MSTest package, pinned to 4.5.3
- Reason: one package, the newest version. Its coverage package isn't MIT, but only the tests use it and it never ships in the exe.
- Decided by: the owner accepted Claude's suggestion.
- Rejected: version 4.0.2 that `dotnet new mstest` writes (older); the separate MSTest.TestFramework and MSTest.TestAdapter packages (leave out the coverage package, but are three references instead of one).

## 2026-12-01: A console program until To do 3
- Replaced 2026-12-02: until To do 6 (above).
- Reason: To do 2 prints its window list in a console. Until then it prints one line and exits, so it can't leave a hidden process behind.
- Decided by: the owner accepted Claude's suggestion.
- Rejected: WinExe from the start, showing nothing at all (you couldn't see that it ran, and To do 2 would change it back).

## 2026-12-01: Private repo, with the owner's own name on commits
- Reason: the project isn't related to the owner's other public work, and the owner is fine with their name on it.
- Decided by: the owner, after being told that name and email show on every commit if the repo goes public, and that changing them later means rewriting history.
- Still kept out of tracked files: the GitHub login, personal paths, and the owner's other projects and accounts.
- Rejected: keeping the owner's real name out of tracked files (Claude's suggestion); the owner doesn't need it here.

## 2026-12-01: Seven to-dos instead of the spec's four stages
- Reason: each stage is bigger than one chat (over ~300 changed lines or more than one thing to test). The GUI test comes after the first overlay, because before that there is no screen to test.
- Decided by: the owner accepted Claude's suggestion.
- Rejected: four stages as written (too big per chat); the GUI test right after the skeleton (nothing to drive yet).

## 2026-12-01: GUI test with posted messages, never real keystrokes
- Reason: real input (SendInput) types into whichever window is in front and moves the real mouse. Posted messages reach only OmniTab's own windows.
- Cost: the real Alt+Tab and the hook itself aren't covered, so they stay on the user's test checklist.
- Decided by: the owner accepted Claude's suggestion.
- Rejected: SendInput.

## 2026-12-01: Not in the first version
- Admin startup mode, browser tabs, snap groups, Ctrl+Alt+Tab, window search, closing windows from the switcher, an installer. What is still open: issues #17 to #21, label `someday`.
- Decided by: the owner accepted Claude's suggestion.

## 2026-12-01: Publish as a self-contained single-file exe
- Reason: the owner asked for it: one file that runs without installing .NET.
- Known cost: probably 70-160 MB (estimate, not measured; measured 2026-12-06: 69.5 MB compressed, see that day's entry), and a new publish for each .NET security fix.
- Decided by: the owner (spec).
- Rejected: a framework-dependent exe, which is much smaller but needs .NET installed.

## 2026-12-01: The hook never swallows Alt's release; OmniTab reinstalls a removed hook
- Reason: a swallowed Alt release leaves Alt stuck down for other programs. Windows silently removes a low-level hook that answers too slowly (at most 1 second) and doesn't tell the program, so OmniTab must check for it. While the hook is gone, Windows' own Alt+Tab works again.
- Source: https://learn.microsoft.com/en-us/windows/win32/winmsg/lowlevelkeyboardproc
- Decided by: the owner accepted Claude's suggestion.

## 2026-12-01: AttachThreadInput only as a fallback
- Reason: it ties OmniTab's input to the other program's, so a hung program can freeze OmniTab (general knowledge, not tested here). A harmless injected key before SetForegroundWindow comes first.
- Decided by: the owner accepted Claude's suggestion.
- Rejected: AttachThreadInput as the normal way (the spec's wording).

## 2026-12-01: "Run as administrator" startup is Later, and only from Program Files
- Reason: a scheduled task with highest privileges that starts an exe from a folder the user can write to lets any program running as the user replace that exe and get admin rights at sign-in.
- Decided by: the owner accepted Claude's suggestion.
- Rejected: the mode in the first version, from any folder (the spec's wording).

## 2026-12-01: Semi-transparent dark look first, acrylic or Mica tried later
- Reason: Windows normally draws those backgrounds only on the active window, and the overlay must not become active (general knowledge, not tested here). Rounded corners and the accent color stay in the first version.
- Decided by: the owner accepted Claude's suggestion.

## 2026-12-01: WPF, WinForms only for the tray icon, MSTest as the only NuGet package
- Reason: WPF has no tray icon of its own and WinForms' NotifyIcon ships with .NET. MSTest is by Microsoft and only the tests use it.
- Follows from it: P/Invoke declarations are written by hand.
- Decided by: the owner accepted Claude's suggestion (WPF and no paid dependencies: the owner's spec).
- Rejected: a tray-icon or P/Invoke NuGet package (H.NotifyIcon, CsWin32): not needed.

## 2026-12-01: .NET 10, not .NET 8
- Reason: .NET 8 and .NET 9 went out of support on 2026-11-10; a self-contained exe would ship an unsupported runtime. .NET 10 is LTS, supported until November 2028, and the only SDK on the owner's PC.
- Source: https://devblogs.microsoft.com/dotnet/dotnet-8-9-end-of-support/
- Decided by: the owner accepted Claude's suggestion.
- Rejected: .NET 8 (the spec's wording).

## 2026-12-01: Build our own
- Reason: the owner wants no paid dependencies and their own program. No free tool was found that shows the switcher on all monitors at once (docs/research/prior-art.md).
- Decided by: the owner accepted Claude's suggestion.
- Rejected: DisplayFusion Pro (does it, but paid); forking AltTabio (Rust, and only a current-monitor filter).
