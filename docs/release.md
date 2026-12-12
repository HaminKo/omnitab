# Making a release

How a new version gets to the repo's Releases page, where the README's download link leads. Claude prepares it on this PC (the /release skill); the owner pushes, tags and publishes. Copy-ready commands with this PC's paths: docs/local.md. Why it works this way: docs/decisions.md, "Version numbers from the first release".

1. **CHANGELOG.md**: the Unreleased lines move under `## [x.y.z] - YYYY-MM-DD`, with an empty `## [Unreleased]` above them. No link references at the bottom.
2. **Version**: `<Version>` in Directory.Build.props, the only place. Semantic Versioning: Added or Changed raise the middle number (0.1.0 to 0.2.0), Fixed only the last (0.1.1).
3. **Docs** that name the current release, if any (none so far).
4. **Checks**: CLAUDE.md "Build specifics": `dotnet build`, `dotnet test`, `dotnet format --verify-no-changes`, the GUI test.
5. **Commit** `Release x.y.z`, before publishing: the exe then names the commit that gets the tag.
6. **Publish**, with the everyday copy Exited (it runs from publish\): `dotnet publish src/OmniTab -p:PublishProfile=win-x64` makes `publish\OmniTab.exe`.
7. **Notices**: `powershell -NoProfile -ExecutionPolicy Bypass -File tools/make-notices.ps1` writes `publish\THIRD-PARTY-NOTICES.txt` from the .NET packs that publish used.
8. **Check the exe**: `(Get-Item publish\OmniTab.exe).VersionInfo.ProductVersion` is `x.y.z+` and the commit of step 5 (`git rev-parse HEAD`).
9. **Notes**: the version's CHANGELOG section, with anything users must do after updating at the top, in a file outside the repo. The first release's notes began with how to install: download, the folder, Windows' "protected your PC" warning.
10. **The owner publishes**: push the commit; `git tag vx.y.z` on it and push the tag; `gh release create vx.y.z` with `publish\OmniTab.exe`, `publish\THIRD-PARTY-NOTICES.txt`, `--title "OmniTab x.y.z"` and the notes file.
11. **Test**: the Releases page shows the version as Latest with both files; the README's "latest release" link leads to it; the downloaded exe starts, and its Details (right-click, Properties) show the version.

The release files keep the same names in every version, so an update replaces `OmniTab.exe` and Start with Windows keeps its path.
