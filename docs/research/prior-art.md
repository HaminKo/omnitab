# Similar tools

Looked up 2026-12-01 from web pages only; no tool was installed or tried. "Not stated" means the page didn't say, not that the tool can't do it.

| Tool | Switcher on all monitors at once | Other monitor options | Price / license |
|---|---|---|---|
| [DisplayFusion](https://www.displayfusion.com/Features/AltTab/) | Yes: "on all monitors, the current monitor, or just the Primary monitor" | all windows, or only the current monitor's | Pro Standard $34 list, one PC ([prices](https://www.displayfusion.com/Purchase/)) |
| [AltTabio](https://sourceforge.net/projects/alttabio/) | not stated | optional current-monitor filter | free, MIT, Rust; 1.4.0, updated 2026-11-08 |
| [AltTabMod](https://github.com/nuxil/AltTabMod) | no | moves Windows' switcher to the mouse's monitor | free, GPL-2.0, C; little activity |
| [AltAppSwitcher](https://github.com/hdlx/AltAppSwitcher) | not stated | not stated ("display options") | free, MIT, C |
| [AltTabby](https://www.stardock.com/news/542079) (Stardock) | not found | a search summary says it can list all displays or only the current one | $9.99 ($7.99 on sale), beta |
| Windhawk mod [Alt+Tab per monitor](https://windhawk.net/mods/alt-tab-per-monitor) | not found (the page didn't load) | a search summary says: only the cursor's monitor's windows, shown there | not found |

Not confirmed:
- DisplayFusion's Alt+Tab being Pro only: from a model's summary of its [Compare page](https://www.displayfusion.com/Compare/), not read word for word.
- That DisplayFusion's overlays are live on all monitors together: its 11.0 changelog, in a search summary, mentions a fixed bug where Alt+Tab "did not update on all monitors" in that mode, which points to yes.
- A built-in Windows 11 setting: one search found only the virtual-desktop and browser-tab options under System > Multitasking.

Dead ends: the Windhawk page and the Windows Central AltTabby article returned no readable text.

To reuse: DisplayFusion's list of modes (all / current / primary monitor, each with all or current-monitor windows) is close to the spec's. AltTabio's code (MIT) may be worth reading for the window filter if ours differs from Windows' list: https://github.com/vibeslop/AltTabio (not read).
