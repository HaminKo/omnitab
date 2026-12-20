# OmniTab

A replacement for Windows 11's Alt+Tab that can show the window switcher on all your monitors at the same time. You can also set it to show only on the monitor you're using.

![OmniTab's switcher on four monitors at once](docs/images/desktop.png)

![A close-up of one panel: a live preview, the icon and the title of each window](docs/images/switcher.png)

## What it does

- Alt+Tab opens OmniTab's switcher on every monitor at once, or only on the monitor you're using.
- Each window shows a live preview, its icon and its title. Release Alt or click a window to switch to it ([more](docs/guide.md#keys)).
- Type part of a window's title or its program's name while the switcher shows: only the matching windows stay. Then let go of Alt, keep typing, and press Enter to switch ([more](docs/guide.md#searching-by-typing)).
- Press Delete, or click the X on a tile, to close a window, as in Windows' own Alt+Tab ([more](docs/guide.md#closing-windows)).
- Alt+Tab lists all windows; Alt+` (the key left of 1) lists on each monitor only the windows on that monitor ([more](docs/guide.md#keys)).
- The switcher can be see-through, blurred or solid, in light or dark colours.
- OmniTab can start with Windows, and Pause OmniTab gives Alt+Tab back to Windows until you click it again.

## Install

OmniTab runs on Windows 11.

1. Download `OmniTab.exe` from the [latest release](../../releases/latest). It's one file with everything OmniTab needs; you don't need to install .NET.
2. Put it in a folder where it can stay, and start it. Windows may say it protected your PC, because the exe isn't signed: click More info, then Run anyway. OmniTab's icon appears in the tray, by the clock; if you don't see it, click the ^ arrow there.
3. To start OmniTab each time you sign in, click its tray icon and tick Start with Windows.

To update, choose Exit in OmniTab's tray menu, put the new `OmniTab.exe` in place of the old one, and start it. What each version changed: [CHANGELOG.md](CHANGELOG.md).

OmniTab runs in the tray, without a main window. To end it, click its tray icon and choose Exit. What it does is written to a log file: see [the guide](docs/guide.md#log).

### Build it yourself

With the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0), clone this repo, and in PowerShell, in the repo's folder, run:

```powershell
dotnet publish src/OmniTab -p:PublishProfile=win-x64
```

This makes `publish\OmniTab.exe`. To try OmniTab without making the exe, run `dotnet run --project src/OmniTab`; it runs until you choose Exit.

## Settings

Alt+Tab lists every window and Alt+` lists on each monitor only its own windows; you can change both keys. Click OmniTab's tray icon to choose whether the switcher shows on every monitor or only on the one you're using, and its look: see-through, blurred or solid, light or dark. OmniTab remembers your choice: see [the guide](docs/guide.md#settings). The same menu can make OmniTab start with Windows, and Pause OmniTab gives Alt+Tab back to Windows until you click it again. Settings... in the menu opens a window with the same settings and the two keys, each with a line on what it does.

## Known limitation

While a program that runs as administrator is in front, Windows hides its key presses from normal programs. OmniTab can't see Alt+Tab there, so Windows' own switcher opens instead. With a normal window in front, the next Alt+Tab opens OmniTab's switcher again.

## Uninstall

1. Click OmniTab's tray icon, untick Start with Windows if it's ticked, and choose Exit.
2. Delete `OmniTab.exe`.
3. Delete OmniTab's settings, its log, the libraries the exe unpacked, and its Start with Windows entry if one is left. In PowerShell:

   ```powershell
   "$env:APPDATA\OmniTab", "$env:LOCALAPPDATA\OmniTab", "$env:TEMP\.net\OmniTab" | Where-Object { Test-Path $_ } | Remove-Item -Recurse -Force
   Remove-ItemProperty "HKCU:\Software\Microsoft\Windows\CurrentVersion\Run", "HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run" -Name OmniTab -ErrorAction SilentlyContinue
   ```

## Credits

- [.NET](https://github.com/dotnet/runtime), [WPF](https://github.com/dotnet/wpf) and [Windows Forms](https://github.com/dotnet/winforms) by Microsoft and the .NET Foundation, MIT license. `OmniTab.exe` contains them; their licenses and third-party notices come with each release as `THIRD-PARTY-NOTICES.txt`.
- [MSTest](https://github.com/microsoft/testfx) by Microsoft, MIT license (only for the tests; it brings other Microsoft packages, all MIT except its [code coverage extension](https://www.nuget.org/packages/Microsoft.Testing.Extensions.CodeCoverage), which has its own Microsoft license).
- [Mono.Cecil](https://github.com/jbevain/cecil) by Jb Evain, MIT license (comes with MSTest, only for the tests).

## License

MIT: see [LICENSE](LICENSE).
