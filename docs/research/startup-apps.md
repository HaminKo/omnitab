# Startup apps: how Windows marks a Run entry "disabled"

Task Manager's Startup apps (and Settings > Apps > Startup) can turn off an entry of the per-user Run key (`HKCU\Software\Microsoft\Windows\CurrentVersion\Run`) without touching it: Windows keeps the Run value and writes a value of the same name under `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run`. Undocumented by Microsoft; what is below comes from forensics blogs and this PC.

## From the sources (not measured here)
- REG_BINARY, 12 bytes. First 4 bytes (a DWORD): 2 or 6 = enabled, 3 = disabled. The other 8 bytes: when it was disabled (a FILETIME), all zeros when enabled.
  - Wrong for this PC (build 26300, measured 2026-11-15, below): Task Manager's Disable wrote 1, not 3. OmniTab counts an odd first byte as off (1 and 3), an even one as on.
- Turning it on again in Task Manager writes 02 00 00 00 and 8 zero bytes back; the Run value is never changed.
- Sysinternals Autoruns disables differently (moves the value to an AutorunsDisabled subkey); not handled.
- Sources: [windowsir: StartupApproved\Run](https://windowsir.blogspot.com/2022/07/does-autostart-really-mean-autostart.html), [part II](https://windowsir.blogspot.com/2022/07/startupapprovedrun-pt-ii.html), [Hexacorn, Beyond good ol' Run key, part 104](https://www.hexacorn.com/blog/?p=5992).

## 2026-11-15: this PC (measured in another of the owner's projects, the same Run key mechanism)
- Every other Run entry (OneDrive, Steam, Discord, Edge and others) had a StartupApproved value 02 00 00 00 00 00 00 00 00 00 00 00. An entry written by a program's own Start with Windows had none.
- Task Manager > Startup apps > Disable on an entry with no value wrote `01 00 00 00` and a FILETIME of the moment of the click. The Run value stayed as it was. One measurement, by a watcher script polling both values every 0.3 s.
- No other place in HKCU held a "disabled" for it: only Run and `RunNotification\StartupTN<name>` = 1 (Windows' "a new startup app" notice, not a disabled state).
- The owner's hand test (Task Manager and Settings, which wrote which wasn't noted): turned off with no value there: `01` and a FILETIME (3 times); turned off while `02 00…` was there: `03` and a FILETIME (once); turned on: `02` and 11 zero bytes (twice). So the first byte looks like flags: 1 = off, 2 = a value written by "turn on" before, 3 = both. The odd/even rule fits all of them.
- A program deleting the value made Task Manager and Settings show the entry on again. With no value, both show it on.

## What OmniTab does (To do 6 step C)
- src/OmniTab.Core/Autostart.cs: the tick is on when the Run value named OmniTab is this exe in quotes (case ignored) and Startup apps' value isn't odd in its first byte. A value for another copy (another folder) is off; a click points it here.
- A click deletes Startup apps' value, ticked or not: the last place the owner changed it wins, and off leaves nothing behind. A tick doesn't write Task Manager's own "on" (02 and zeros): no value counts as on.
- The owner's test (2026-12-06, To do 6 step C): Task Manager's Disable on OmniTab's entry turned the tick off, and a click turned it on again, Task Manager then showing Enabled. The bytes Task Manager wrote weren't recorded.
- Tests: unit tests (tests/OmniTab.Tests/AutostartTests.cs) in `HKCU\Software\OmniTab-tests\<guid>`; the GUI test in `HKCU\Software\OmniTab-gui-test` (writes 01 and a FILETIME, then checks a click turns it on and deletes the value). Neither touches Windows' own keys; the GUI test checks Windows' OmniTab values are the same before and after.
