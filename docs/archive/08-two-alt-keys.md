# To do 8: Releasing one Alt while the other is held ends the switch (small)

Goal, in the user's words: yes to the review note "releasing one Alt key while the other Alt is still held ends the switch" (To do 2, step B; no case seen).

## Problem / Goal
Hold Left Alt, press Tab (the switcher opens), then press and release Right Alt by accident: OmniTab switches right away, although Left Alt is still held. The next Tab opens a new switch instead of moving the selection. It should switch only when the last Alt key goes up.

## Read first
- src/OmniTab.Core/KeyRules.cs, `OnKey` (the Alt branch) and `KeyEvent.AltDown`.
- src/OmniTab/KeyboardHook.cs, `OnKey` (where `AltDown` comes from: the event's LLKHF_ALTDOWN flag).
- docs/decisions.md 2026-12-02 "Each key goes one way from its press to its release" (Alt is never swallowed; that stays).

## Approach
- For an Alt key's own event, the hook asks Windows whether the other Alt key is down (GetAsyncKeyState of VK_LMENU or VK_RMENU: accurate inside the hook, because it isn't the key being handled), and passes that as `AltDown`. `KeyRules` switches on an Alt release only when no other Alt is held.
- No state kept in `KeyRules` for it, so a missed release (lock screen) can't leave it wrong.
- On the Korean layout, Right Alt may arrive as the Hangul key (VK_HANGUL) instead of VK_RMENU (untested): check first how the hook sees Right Alt on this PC.

## Ask the user
- Whether to build it at all, as no one has seen it happen: suggested: only if it happens to you.

## Test
- Claude: a KeyRules unit test (Left Alt held, Right Alt down and up: still switching; Left Alt up: switch); the random-sequence test still passes.
- User: hold Left Alt, Tab, press and release Right Alt: the console prints nothing; release Left Alt: "would switch to".
