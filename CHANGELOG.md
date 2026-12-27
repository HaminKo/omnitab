# Changelog

What each version of OmniTab gives you, newest first. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the version numbers follow [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Changed
- Two hotkeys instead of the "Each monitor shows only its own windows" setting: Alt+Tab lists all windows, and Alt+` lists on each monitor only its own windows. The settings window changes either key, or turns one off. If you had that setting on, the two keys start swapped, so Alt+Tab keeps doing what it did. Once this version saves its settings, version 0.1.0 reads that file as broken and starts with its defaults.

### Fixed
- A key no longer stays stuck down after Alt+Tab into and out of a program running as administrator. It could stop other programs' keyboard shortcuts from working.
- The first Tab or Enter after coming back from such a program is no longer lost, unless you press it within 2 seconds.

## [0.1.0] - 2026-12-12

### Added
- Alt+Tab opens OmniTab's window switcher on every monitor at once, or only on the monitor you're using.
- Each window shows a live preview, its icon and its title. Release Alt or click a window to switch to it.
- Type part of a window's title or its program's name to keep only the matching windows, then press Enter to switch.
- Press Delete, or click the X on a tile, to close a window.
- Each monitor can list all windows, or only the windows on that monitor.
- The switcher can be see-through, blurred or solid, in light or dark colours.
- A tray icon with a menu and a settings window. OmniTab can start with Windows, and Pause gives Alt+Tab back to Windows.
