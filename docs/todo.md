## Where we are
- Now: To do 2, step C (Removed-hook check and the harmless key)
- Next: To do 3, 4, 5, 6, 7
- Updated: 2026-12-02

## To do
Next number: 9. Numbers are permanent: never renumber or reuse one; to move a to-do, move its line.

### Now
- To do 2: Keyboard hook, window list and MRU order (medium; user 2026-12-01): docs/todo/02-hook-window-list.md

### Bugs me
- To do 3: One overlay on the primary monitor, and switching (large; user 2026-12-01): docs/todo/03-single-overlay.md
- To do 4: GUI test and screenshots (medium; user 2026-12-01): docs/todo/04-gui-test.md
- To do 5: Overlays on all monitors, and the display modes (large; user 2026-12-01): docs/todo/05-multi-monitor.md
- To do 6: Settings, tray menu, Start with Windows, Pause (medium; user 2026-12-01): docs/todo/06-settings-tray.md
- To do 7: Polish, publish profile and README (medium; user 2026-12-01): docs/todo/07-polish-publish.md

### Someday
- To do 8: Releasing one Alt while the other is held ends the switch (small; user 2026-12-02): docs/todo/08-two-alt-keys.md

## Later, only if the user asks
- "Run as administrator" startup mode (a scheduled task with highest privileges), only for a copy in Program Files
- Browser tabs as their own tiles
- Snap groups
- Ctrl+Alt+Tab (the switcher that stays open)
- Searching windows by typing
- Closing windows from the switcher
- An installer

## Writing a to-do
- Number: the "Next number" (then raise that line by one). The line goes under Someday, unless the user says it bugs them or wants it soon: then under Bugs me where the user says (at most 5 there, so ask which one drops back to Someday), and "Next:" and "Updated:" in "Where we are" change with it.
- Title with size (small / medium / large) and the goal in the user's words.
- Problem / Goal: what is wrong or wanted, with an example. For a bug or research to-do, also what the user has seen (it exists, where, what works) and what is already ruled out.
- Read first: files and functions to look at, outside references.
- Approach: the suggested design, what to reuse.
- Ask the user: open questions, each with a suggested answer.
- Test: what Claude checks, and what the user tests by hand.

Every to-do is its own file, docs/todo/NN-name.md (two-digit number, short name), starting "# To do N: title (size)" and holding the parts above (later also its Progress list). This list holds one line per to-do: `- To do N: title (size; user YYYY-MM-DD): docs/todo/NN-name.md`. When a to-do is finished, finish-step moves its file unchanged to docs/archive/.

## Before a public release
Items only this project needs before going public go here; /release adds the standard ones before the first release.
