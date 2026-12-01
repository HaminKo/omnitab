# OmniTab

A replacement for Windows 11's Alt+Tab that can show the window switcher on all your monitors at the same time. You can also set it to show only on the monitor you're using.

## Status

Just started: there is nothing to run yet.

## Install and run

You need Windows 11 and the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). Once the first version is built, you start it from the project folder with:

```powershell
dotnet run --project src/OmniTab
```

## Known limitation

While a program that runs as administrator is in front, Windows hides its key presses from normal programs. OmniTab can't see Alt+Tab there, so Windows' own switcher opens instead.

## Credits

- [.NET](https://github.com/dotnet/runtime), [WPF](https://github.com/dotnet/wpf) and [Windows Forms](https://github.com/dotnet/winforms) by Microsoft and the .NET Foundation, MIT license.
