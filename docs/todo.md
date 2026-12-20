## Where we are
- Now: To do 16, step B (hotkeys in the settings window)
- Next: no to-dos under Bugs me
- Updated: 2026-12-20

## To do
Next number: 17. Numbers are permanent: never renumber or reuse one; to move a to-do, move its line.

### Now
- To do 16: A hotkey for each window filter, both changeable in the settings (large; user 2026-12-20): docs/todo/16-two-hotkeys.md

### Bugs me

### Someday

## Later, only if the user asks
- "Run as administrator" startup mode (a scheduled task with highest privileges), only for a copy in Program Files
- Browser tabs as their own tiles
- Snap groups
- Ctrl+Alt+Tab (the switcher that stays open)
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
- [x] License: a LICENSE file. Done 2026-12-12: MIT, "the OmniTab authors" (docs/decisions.md).
- [x] Screenshot in the README: docs/images/desktop.png, the owner's four monitors with private parts blurred, plus the switcher.png close-up (2026-12-12)
- [x] README follows the README rule (trim-readme skill). Checked 2026-12-12: already fits (63 lines, longest section Install at 18, install from line 19).
- [x] Docs checked against the code by a fresh subagent. Done 2026-12-12: 14 findings, all decided; docs/research/docs-review.md.
- [x] CHANGELOG.md started, the first version under Unreleased (2026-12-12)
- [x] Nothing private in the files or the history (last). Done 2026-12-12: text and history clean; tile titles in the picture named other projects, now blurred, and the public repo is a new one with the history rewritten (docs/decisions.md).
