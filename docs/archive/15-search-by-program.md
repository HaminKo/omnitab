# To do 15: Searching windows by their program's name too (medium)

Goal, in the user's words: "Anyway to search for the application that created the window as well?" (2026-12-11, after testing To do 14).

## Problem / Goal
Typing in the switcher (To do 14) matches only the window's title. Many windows don't name their program: in the owner's test, typing "steam" didn't find Steam's "Friends List" window. Wanted: the search also matches the program that made the window. Example: "steam" leaves both Steam windows ("Steam" and "Friends List"), "chrome" every Chrome window, "notepad" every Notepad window, whatever their titles.

To do 14 step A left this out because each window's program would have to be read at every Alt+Tab (docs/decisions.md, 2026-12-11 "Typing while Alt is held narrows ...", Rejected).

## Read first
- src/OmniTab.Core/SwitcherLists.cs, `Matching` (about line 280: the title match, case ignored); src/OmniTab.Core/WindowInfo.cs (a window's facts; a program name would be one more).
- src/OmniTab/WindowReader.cs `ReadAll` (reads the windows at each Alt+Tab, 1 to 8 ms for about 560 top-level windows in the owner's log); src/OmniTab/IconReader.cs (already finds a Store app's own app through the shell: the same problem for its name).
- src/OmniTab/Overlay.cs: the search line's label "Search titles: " (`AddSearchLine`), which would no longer be exact.
- docs/archive/14-search-by-typing.md (the search's rules) and docs/research/overlay.md (the times of each part of an Alt+Tab, which the log keeps).

## Approach
- Each window gets its program's name: GetWindowThreadProcessId, then OpenProcess with PROCESS_QUERY_LIMITED_INFORMATION and QueryFullProcessImageNameW for the exe's path. The name: the file's description from its version info ("Steam", "Google Chrome", "Visual Studio Code"), else the file name without ".exe". Cached by exe path for the program's life, so an Alt+Tab reads only a process id and a path per window (a few ms for ~30 windows, an estimate: measure and log it).
- Store apps run inside ApplicationFrameHost.exe: the real app is the process of a child window (Windows.UI.Core.CoreWindow), or its name comes from the shell as IconReader does for the icon.
- A program running as administrator: QueryLimitedInformation usually still works; if not, the window is matched by its title only.
- In Core, unit-tested: a window matches when its title or its program's name holds the text, case ignored. Everything else about the search stays as it is.
- GUI test: the test windows belong to GuiTest.exe, so a search for the test's program name leaves every test window and none of the owner's.

## Ask the user
- The name matched: the program's description ("Google Chrome") or its file name ("chrome")? Suggested: both (the description first, the file name too), so "chrome" and "google" both work.
- The search line's label: "Search titles: " no longer fits. Suggested: "Search: ".
- Show the program's name on the tile? Suggested: no, the tile keeps its icon and title.
- Store apps: worth the extra work now? Suggested: yes if it's small; else a Someday to-do, with Store apps matched by title only.

## Test
- Claude: unit tests for the match (title, program name, neither, case); the GUI test types the test program's name; the log line of an Alt+Tab shows how long reading the programs took.
- User: type "steam", "chrome" and part of a program's name that isn't in any title; a Store app (Calculator) by its name; a program running as administrator.
