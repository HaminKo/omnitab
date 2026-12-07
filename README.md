# OmniTab

A replacement for Windows 11's Alt+Tab that can show the window switcher on all your monitors at the same time. You can also set it to show only on the monitor you're using.

## Status

Work in progress: while OmniTab runs (its icon is in the tray, by the clock), Alt+Tab opens OmniTab's switcher on every monitor at once, or only on the monitor you're using, with a live preview, the icon and the title of each window. Each monitor can list all windows or only its own. Release Alt or click a window to switch to it.

## Install and run

You need Windows 11 and the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). Start it from the project folder with:

```powershell
dotnet run --project src/OmniTab
```

OmniTab has no window of its own. To end it, right-click its tray icon and choose Exit. What it does is written to a log file: see [the guide](docs/guide.md#log).

## Settings

Right-click OmniTab's tray icon to choose whether the switcher shows on every monitor or only on the one you're using, whether each monitor lists only its own windows, and its look: see-through, blurred or solid, light or dark. OmniTab remembers your choice: see [the guide](docs/guide.md#settings). The same menu can make OmniTab start with Windows, and Pause OmniTab gives Alt+Tab back to Windows until you click it again.

## Known limitation

While a program that runs as administrator is in front, Windows hides its key presses from normal programs. OmniTab can't see Alt+Tab there, so Windows' own switcher opens instead.

## Credits

- [.NET](https://github.com/dotnet/runtime), [WPF](https://github.com/dotnet/wpf) and [Windows Forms](https://github.com/dotnet/winforms) by Microsoft and the .NET Foundation, MIT license.
- [MSTest](https://github.com/microsoft/testfx) by Microsoft, MIT license (only for the tests; it brings Microsoft's [code coverage](https://github.com/microsoft/codecoverage) package, which has its own Microsoft license).
- [Mono.Cecil](https://github.com/jbevain/cecil) by Jb Evain, MIT license (comes with MSTest, only for the tests).
