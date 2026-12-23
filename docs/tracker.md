# Tracker: this project's rules for issues

The to-dos are GitHub issues on a Projects board (title and number: the Tracker line in CLAUDE.md; address: docs/local.md). How the board, the statuses, the script and the closing lines work, for every project: `~/.agents/skills/build-issue/github-tracker.md`. Here is only what this project adds. Why it moved here: docs/decisions.md, 2026-12-23.

## Numbers
- #N = To do N from 3 on. Numbers are permanent; gaps are normal.
- **To do 1 and 2 have no issue**: they are only in docs/archive (01-skeleton.md, 02-hook-window-list.md). #1 and #2 are the owner's old test issues: leave them alone and off the board. `tracker.py check` reports "#1 is open but not on the board" as long as #1 is open; that is expected.
- The full text of To dos 3 to 16 is docs/archive/NN-name.md; their closed issues only point there. "docs/todo/NN-name.md" in older text is now docs/archive/NN-name.md.
- "Later" in older text: the open issues #17 to #21, label `someday`.

## Order
- **Todo:** what bugs the owner or what they want soon, in the owner's order, at most 5 (a 6th: ask which one drops back to Backlog). The next build is the first card there.
- **Backlog:** everything else, unordered.

## Labels
- `on-hold`: waits for a condition the body names. `research-first`: needs research before a plan. `someday`: only if the owner asks; don't propose it. `steps`: has step sub-issues. No area labels.
- Milestone "Public release": what only this project needs before a public release (/release adds the standard items). It doesn't exist yet: create it with the first such issue.

## Writing an issue
The sections of .github/ISSUE_TEMPLATE/todo.md, so that a one-line message can start the build:
- Title: the goal in the owner's words. Size, Model and Status are board fields.
- Problem / Goal: what is wrong or wanted, with an example. For a bug or research issue, also what the owner has seen (it exists, where, what works) and what is already ruled out. Quote the owner.
- **The repo is public: everyone can read issues and comments.** No personal paths, GitHub login, or names of the owner's other projects and accounts; no window titles from the owner's screen in logs or screenshots.
