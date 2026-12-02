# Build setup (.NET 10, WPF, MSTest)

Measured 2026-12-01 with SDK 10.0.404 in throwaway projects outside the repo, unless marked otherwise.

## PerMonitorV2 with WPF and WinForms in one project
- An app manifest with PerMonitorV2 plus `UseWindowsForms` gives WFO0003 ("Remove high DPI settings from app.manifest ..."). With warnings as errors the build fails.
- The same manifest without `UseWindowsForms`: no warning.
- With WFO0003 in `NoWarn` the build passes and the process really is PerMonitorV2 (`GetThreadDpiAwarenessContext` compared with -4: true).
- WinForms' own way (`ApplicationHighDpiMode` in the project file, no manifest) builds, but the process is **not** PerMonitorV2 (the same comparison: false). Likely reason (not tested): that setting only acts through WinForms' generated startup code, which a WPF app doesn't run. So: manifest plus `NoWarn` for this one code.

## Console or windowed program
- `OutputType` Exe in the project file gives a console program and WinExe a windowed one (checked with `file` on the exe). The SDK didn't turn Exe into WinExe, with or without `DisableWinExeOutputInference`.

## NuGet
- The user-level NuGet configuration on the owner's PC has no package sources (`dotnet nuget list source`: "No sources found."), so MSTest can't be restored without one. Projects without NuGet packages build fine.
- MSTest (nuget.org, 2026-12-01): newest 4.5.3; `dotnet new mstest` writes 4.0.2. The `MSTest` package is MIT, like Microsoft.NET.Test.Sdk, which it brings along. It also brings Microsoft.Testing.Extensions.CodeCoverage, which has its own license file instead of MIT (below).
- With the repo's `nuget.config` (only nuget.org) MSTest 4.5.3 restores and runs here through plain `dotnet test` (VSTest, the default; no global.json). A broken assertion fails it with exit code 1.
- The test project ends up with 18 packages: 17 by Microsoft, plus Mono.Cecil. None of them reach the app's output folder.
- The coverage package's license is "Microsoft .NET Library", free to use for developing and testing (only its first lines read).
- NuGet's audit: with the audit data unreachable (a dead audit source) and an empty obj folder, `dotnet build` with warnings as errors failed with NU1900; with NU1900 in `WarningsNotAsErrors` it was only a warning. The dead source also gave NU1905, which the app's own configuration doesn't cause (it sets no audit source).

## A build that lost WPF's generated App.g.cs
- 2026-12-02, once: the owner's `dotnet run` failed with CS2001, "Source file '...obj\Debug\net10.0-windows\App.g.cs' could not be found". A minute later `dotnet build` and the same `dotnet run` passed with no change.
- Seen at that moment: VS Code's C# Dev Kit build host was running (it builds the project in the background after files change), and the files in obj were rewritten within the same 2 seconds as the failed build.
- Likely cause (not proven): two builds at once in the same obj folder, the background one and the owner's. Fix: run the command again. If it keeps happening, look for a way to keep the two apart.

## Sources
- WFO0003: https://learn.microsoft.com/en-us/dotnet/desktop/winforms/compiler-messages/wfo0003
- MSTest: https://www.nuget.org/packages/MSTest/4.5.3; coverage package license: https://www.nuget.org/packages/Microsoft.Testing.Extensions.CodeCoverage/18.12.0/License
- Mono.Cecil: https://github.com/jbevain/cecil (MIT, from its package file)
