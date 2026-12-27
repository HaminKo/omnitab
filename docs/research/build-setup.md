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
- With the repo's `nuget.config` (only nuget.org) MSTest 4.5.3 restores and runs here through plain `dotnet test` (VSTest, the default; no global.json at the time). A broken assertion fails it with exit code 1.
- The test project ends up with 18 packages: 17 by Microsoft, plus Mono.Cecil. None of them reach the app's output folder.
- The coverage package's license is "Microsoft .NET Library", free to use for developing and testing (only its first lines read).
- NuGet's audit: with the audit data unreachable (a dead audit source) and an empty obj folder, `dotnet build` with warnings as errors failed with NU1900; with NU1900 in `WarningsNotAsErrors` it was only a warning. The dead source also gave NU1905, which the app's own configuration doesn't cause (it sets no audit source).

## A build that lost WPF's generated App.g.cs
- 2026-12-02, once: the owner's `dotnet run` failed with CS2001, "Source file '...obj\Debug\net10.0-windows\App.g.cs' could not be found". A minute later `dotnet build` and the same `dotnet run` passed with no change.
- Seen at that moment: VS Code's C# Dev Kit build host was running (it builds the project in the background after files change), and the files in obj were rewritten within the same 2 seconds as the failed build.
- Likely cause (not proven): two builds at once in the same obj folder, the background one and the owner's. Fix: run the command again. If it keeps happening, look for a way to keep the two apart.

## Publishing one self-contained exe (To do 7 step C)
Measured 2026-12-06 in the repo, SDK 10.0.404; the profile is src/OmniTab/Properties/PublishProfiles/win-x64.pubxml.
- Restore for win-x64 needs Microsoft's runtime packs (Microsoft.NETCore.App.Runtime.win-x64 and Microsoft.WindowsDesktop.App.Runtime.win-x64, about 130 MB each unpacked) from nuget.org through the repo's nuget.config; they were already in the NuGet cache here. The first publish took 13 s, later ones 2 to 7 s.
- Sizes of OmniTab.exe (all single-file, native libraries inside):

  | Settings | Size |
  |---|---|
  | uncompressed | 173 MB |
  | compressed | 75.5 MB |
  | compressed, `SatelliteResourceLanguages=en` (the profile) | 69.5 MB |

  The old estimate (70 to 160 MB, docs/decisions.md 2026-12-01) was close.
- Start time, from the process start until the test copy's command window exists, 6 warm starts each: compressed 727 to 822 ms (about 750); uncompressed 550 to 587 ms; the Debug build (framework-dependent) 556 to 576 ms. So compression costs about 0.2 s at each start.
- First start: the exe unpacks WPF's native libraries (5 files, 7.8 MB) into `%TEMP%\.net\OmniTab\<id>`, a new `<id>` for each publish; old ones stay until deleted (by hand or by Windows' temporary-file cleanup). Copies of the same exe share one `<id>` folder, and a running copy keeps 3 of its DLLs loaded, so deleting the folder fails with "Access to the path ... is denied" while any copy runs (seen 2026-12-06 in To do 7 step D's uninstall test: the README's copy was Exited, publish\OmniTab.exe still ran).
- The profile's `DebugType` reached only the app project: OmniTab.Core.pdb still landed beside the exe. `DebugType` embedded for Release builds in Directory.Build.props covers both projects (no .pdb in publish\).
- The published exe passed the whole GUI test (208 checks): a GuiTest build folder (`dotnet build -p:OutDir=...`) with its OmniTab.exe, OmniTab.deps.json and OmniTab.runtimeconfig.json replaced by the published exe; OmniTab.dll stays, as GuiTest reads its constants. Its tray-icon checks read that OmniTab.dll, so they cover the build, not the published exe (its tray icon: the owner's test).
- The exe's Details tab shows Product version "1.0.0+" and the commit (the SDK adds it on its own); OmniTab's log prints the first 7 characters at start. Since 2026-12-12 the version is set (`Version` in Directory.Build.props): "0.1.0+" and the commit.
- Once: a publish right after editing Directory.Build.props failed with NETSDK1047 ("Assets file ... doesn't have a target for 'net10.0-windows/win-x64'"); the same command right after passed. Likely the same cause as the lost App.g.cs above (VS Code's background build restoring without win-x64 at the same moment; not proven). Fix: run it again.

## Icons (To do 7 step C)
- tools/make-icons.ps1 draws OmniTab.ico and OmniTab-paused.ico with Windows PowerShell 5.1's System.Drawing: 16, 20, 24, 28, 32, 36, 40, 48, 64 px as classic 32-bit bitmaps (the tray's sizes for 100 % to 225 % among them), 256 px as PNG (as Windows' own icons are), about 55 KB each.
- .NET Framework's `Icon` class (the one PowerShell 5.1 has) skips PNG images in an .ico: asked for 256 px, it gave 64. Windows and .NET 10 read them (Explorer shows the exe's icon; the GUI test reads it).
- The tray loads the icon at `SystemInformation.SmallIconSize` (24 px at 150 %) from the files built into OmniTab.dll; `new Icon(stream, size)` takes the exact size when the file has it. Loaded once at start: after the primary monitor's scale changes, Windows stretches the old size until OmniTab starts again (as the drawn icon before it; not seen by the owner).

## GitHub checks (issue #24)
- .github/workflows/checks.yml. See the runs with `gh run list`, a failed one's output with `gh run view <id> --log-failed`. The "Run workflow" button (a manual start) shows only once the file is on main.
- Measured on the development PC (2026-12-26, SDK 10.0.404): in fresh clones, with an empty NuGet package cache, `dotnet build`, `dotnet test` and `dotnet format --verify-no-changes` pass with CRLF files and with LF files.
- Measured on GitHub (2026-12-27, image windows-2025-vs2026 20261213.340.1; runs 52124105282 and 52124105368):
  - Both: SDK 10.0.405 (the image also has 11.0.101), files checked out with CRLF (`i/lf w/crlf`), 0 build warnings, no notes about old action versions.
  - Green run: the job took 78 s (build 28 s, test 9 s with 311 passed, format 22 s).
  - Planted fault (one broken assertion on a throwaway branch): red at `dotnet test`, 1 failed and 310 passed, format skipped, 47 s. GitHub's email about the failed run arrived.
- **A commit with neither a check nor an X was not tested by GitHub.** Look with `gh run list`. Seen 2026-12-27: the first push, of two new branches at once, started no run in 42 minutes, with Actions allowed, the workflow file on both, no problem on GitHub's status page and other public repos' pushes starting runs. Deleting both branches on GitHub and pushing the same commits one at a time started both runs within about 3 s. **Cause unknown**; the workflow file was not it.
- What a clone on the PC can't show: GitHub's SDKs, its Windows (Server 2025, not Windows 11), its Git settings, its language and time zone.

## Sources
- GitHub's Windows image and its SDKs: https://github.com/actions/runner-images/blob/main/images/windows/Windows2025-VS2026-Readme.md; its Git install: https://github.com/actions/runner-images/blob/main/images/windows/scripts/build/Install-Git.ps1; the installer's default: https://github.com/git-for-windows/build-extra/blob/main/installer/install.iss
- setup-dotnet (which SDK is used, global.json): https://github.com/actions/setup-dotnet#readme
- Events, pull requests included: https://docs.github.com/en/actions/reference/workflows-and-actions/events-that-trigger-workflows
- Single-file publishing (native libraries, compression, the unpack folder): https://learn.microsoft.com/en-us/dotnet/core/deploying/single-file/overview
- WFO0003: https://learn.microsoft.com/en-us/dotnet/desktop/winforms/compiler-messages/wfo0003
- MSTest: https://www.nuget.org/packages/MSTest/4.5.3; coverage package license: https://www.nuget.org/packages/Microsoft.Testing.Extensions.CodeCoverage/18.12.0/License
- Mono.Cecil: https://github.com/jbevain/cecil (MIT, from its package file)
