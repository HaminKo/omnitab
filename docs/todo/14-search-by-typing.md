# To do 14: Searching windows by typing (large)

Goal, in the user's words: "add a to-do for searching windows by typing" (2026-12-11, picked from the Later list after To do 12; the Later line was "Searching windows by typing").

## Problem / Goal
With many windows open, finding one by its tile means reading every panel. Wanted: while the switcher is open, typed letters narrow the tiles to the windows whose title holds them. Example: Alt+Tab, then type "note": only the Notepad windows and a "Meeting notes" document stay; the first match is selected, and switching works as usual.

Windows' own Alt+Tab has no search. Typing while holding Alt is awkward: one hand holds Alt, so mostly the other hand's letters can be typed. That makes "when does the switcher close" the main design question (Ask the user).

## Read first
- docs/decisions.md: 2026-12-03 "While switching, every key but the modifiers is swallowed", 2026-12-02 "Each key goes one way from its press to its release", 2026-12-07 "Only the last Alt key's release ends a switch" (To do 8), 2026-12-07 "Delete closes the selected window" (To do 9 step A: a key that changes the list while it's open). docs/review.md, "The keyboard hook" and "Must keep working".
- src/OmniTab.Core/KeyRules.cs (`OnKey`: what is swallowed while switching, and the commands), SwitchCommand.cs (the commands are a plain enum: a typed letter needs to carry its character), SwitcherLists.cs (`Open`, `WithWindows`: the lists and selections, which a search would narrow), WindowFilter.cs.
- src/OmniTab/Overlay.cs: the "No windows on this monitor" line (`NoWindowsText`), a model for "No windows match"; src/OmniTab.Core/TileLayout.cs: room for a line showing the typed text.
- src/OmniTab/KeyboardHook.cs (the hook posts commands and must return at once); src/OmniTab/GuiTestWindow.cs and `GuiTestContract` (the GUI test posts commands; typed letters need a message of their own).
- The Later item "Ctrl+Alt+Tab (the switcher that stays open)" in docs/todo.md: a switcher that stays open after Alt's release is shared ground.

## Approach
- In Core, unit-tested: a search text on `SwitcherLists`; each panel lists only the windows whose title contains it, case ignored, in MRU order; the selection goes to the first match, and back to its usual place when the text is cleared. With the window filter on, each monitor searches its own windows.
- KeyRules: while switching, letters A to Z, digits and Space (already swallowed today) add a character; Backspace removes one. Read from the virtual-key code, not the keyboard layout, so it works the same with the US and Korean layouts (Alt held, so no IME composing). Delete keeps closing the selected window; Tab, the arrows, Esc and Alt keep their meaning.
- The panels: the typed text in a line at the top of each panel; a panel with no match says "No windows match" (and letting go of Alt there does nothing, as with an empty monitor).
- Likely two steps: A, typing while Alt is held (filter, keys, the panel's line, GUI test); B, if the owner wants it, the switcher staying open after Alt's release once typing started, which changes a safety rule and needs its own review.

## Ask the user
- When does the switcher close while searching? Suggested: as soon as a letter is typed it stays open after Alt's release, so both hands can type; Enter or a click switches, Esc cancels. This changes the rule that Alt's release ends a switch, so the hook swallows keys without Alt held until then (step B). Alternative: only while Alt is held (step A alone): simpler and safer, but one-handed typing.
- What is matched? Suggested: the window's title only, anywhere in it, case ignored (most titles end with the program's name). The program's file name (e.g. "chrome") would need reading each window's process.
- Latin letters and digits only, from the key pressed? Suggested: yes; Hangul titles can't be found by typing for now.
- Does a search remember its text at the next Alt+Tab? Suggested: no, each Alt+Tab starts empty.

## Test
- Claude: unit tests for the search in SwitcherLists and for the keys in KeyRules (letters swallowed and turned into characters only while switching, Backspace, a letter's press and release going the same way, Alt never swallowed); a GUI test step that types with a posted message, checks which tiles remain, the selection, "No windows match" and a switch to a match; a screenshot of a panel with a search.
- User: Alt+Tab and type part of a title; Backspace; a text that matches nothing; Esc; with the window filter on; with the Korean layout active; and that Windows' Alt+Tab works and Alt isn't stuck with OmniTab paused or exited.

## Progress
Answers (owner, 2026-12-11, "go with your suggestions"): only while Alt is held (staying open after Alt's release is not built; a to-do of its own if wanted); the title only, anywhere, case ignored; A to Z, 0 to 9 and Space from the key pressed; no memory at the next Alt+Tab; the selection starts anew at each key, one step from the window in front. Also: no-match panels stay up with "No windows match"; keys before the panels show count; held keys repeat; no typing with Ctrl; Delete and a display change keep the search; one log line per key. docs/decisions.md, 2026-12-11.
- [x] Step A: typing narrows the tiles. Core: `SwitchCommand.Type` and `Erase`, the typed character in `KeyResult`, `KeyRules` while switching, the search in `SwitcherLists` (kept by `WithWindows` and a display change). App: the hook hands on the character, a key lays the panels out again, "No windows match". GUI test step; unit tests; README, guide, decisions. Committed as a check-in, all checks passing; not tested by the owner as a whole (below).
- Owner's first test (2026-12-11): typing with Alt held is very hard, and there's no way to see what was typed or what it matches. New plan (the owner took Claude's suggestions): step B shows the text, a new step C keeps the switcher open once typed, and the owner tests A to C once, after step C. B and C are committed as check-ins when their checks pass. docs/decisions.md, 2026-12-11 (second entry).
- [ ] Step B: the line "Search titles: " and the typed text at the top of each panel, only once something was typed (a plain Alt+Tab looks as now): room in `TileLayout`, the text cut with "..." when long, also on a "No windows match" panel; the GUI test checks it; a `search` screenshot.
- [ ] Step C: once a character was typed in this switch, Alt's release no longer ends it: typing goes on without Alt; Enter or a click on a tile switches; Esc, or another window taking the front (a click elsewhere), closes it. Esc and Enter end the switch inside the hook's rules (`KeyRules`), so a hung app can't keep keys swallowed; this replaces the lost-Alt check as the safety net then. Its own review (it changes what the hook swallows). Open for its chat: what else ends it (a time limit, the Windows key, Alt+Tab again), Tab and the arrows without Alt, the README and guide wording ("keep holding Alt").
