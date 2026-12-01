# To do 1: Skeleton and checks (small)

Goal, in the user's words: "A solution that builds with `dotnet build`."

## Problem / Goal
An empty solution in which every check runs and passes, so the next to-dos start on firm ground.

## Read first
- docs/spec.md, Tech stack and Deliverables; docs/decisions.md.
- The similar .NET project named in docs/local.md: its Directory.Build.props and .editorconfig.

## Approach
- `OmniTab.slnx` with three projects:
  - `src/OmniTab.Core`: plain code without Win32 calls (window filter, MRU order, selection).
  - `src/OmniTab`: the WPF app (`UseWPF`, and `UseWindowsForms` for the tray icon), with an app manifest for PerMonitorV2.
  - `tests/OmniTab.Tests`: MSTest, with one test that really checks something in Core.
- `Directory.Build.props`: `net10.0-windows`, nullable on, implicit usings off, warnings as errors. A short `.editorconfig`.
- The app shows nothing yet and exits, so it can't leave a hidden process behind.
- Measure each check's time and write it into CLAUDE.md "Build specifics". Add MSTest to README Credits.

## Ask the user
- Single-instance lock (a named mutex) now or in To do 6? Suggested: in To do 2, as two copies of the hook would be confusing to test.

## Test
- Claude: `dotnet build`, `dotnet test` (also once with a broken assertion, to see it fail), `dotnet format --verify-no-changes`, `dotnet run --project src/OmniTab`.
- User: run the same commands in the VS Code terminal.
