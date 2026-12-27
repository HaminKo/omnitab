using System;
using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OmniTab.Core;

namespace OmniTab.Tests;

[TestClass]
public sealed class KeyRulesTests
{
    private const int LeftAlt = VirtualKeys.LeftAlt;
    private const int Tab = VirtualKeys.Tab;
    private const int Escape = VirtualKeys.Escape;
    private const int LetterA = VirtualKeys.A;
    private const int LetterB = VirtualKeys.A + 1;
    private const int F4 = 0x73;
    private const int Period = 0xBE;
    private const int Backtick = 0xC0;
    private const int Minus = 0xBD;

    // Keys the hook sees one right after another, none of them down in Windows before: enough
    // for the rules that don't look at either. PcKeys has both.
    private static KeyResult Down(KeyRules rules, int key, bool alt = true, bool shift = false, bool ctrl = false)
    {
        return rules.OnKey(new KeyEvent(key, IsDown: true, alt, shift, ctrl, WasDown: false, Time: 0));
    }

    private static KeyResult Up(KeyRules rules, int key, bool alt = true)
    {
        return rules.OnKey(new KeyEvent(key, IsDown: false, alt, ShiftDown: false, CtrlDown: false, WasDown: false, Time: 0));
    }

    // The keyboard with Windows' own record of which keys are down, and keys the hook misses,
    // as with a window running as administrator in front.
    private sealed class PcKeys
    {
        private long _now = 100_000;

        public KeyRules Rules { get; } = new();

        // The keys Windows has down.
        public HashSet<int> InWindows { get; } = [];

        public void Wait(int milliseconds)
        {
            _now += milliseconds;
        }

        public KeyResult Down(int key)
        {
            return Seen(key, isDown: true);
        }

        public KeyResult Up(int key)
        {
            return Seen(key, isDown: false);
        }

        public void DownMissed(int key)
        {
            _now += 40;
            InWindows.Add(key);
        }

        public void UpMissed(int key)
        {
            _now += 40;
            InWindows.Remove(key);
        }

        // Alt+Tab, with Alt released first, to a window where the hook misses Tab's release.
        public void SwitchToAdministratorWindow()
        {
            Down(LeftAlt);
            Assert.AreEqual(Swallowed(SwitchCommand.OpenForward), Down(Tab));
            Assert.AreEqual(Passed(SwitchCommand.Switch), Up(LeftAlt));
            UpMissed(Tab);
        }

        private KeyResult Seen(int key, bool isDown)
        {
            _now += 40;
            KeyResult result = Rules.OnKey(new KeyEvent(
                key,
                isDown,
                AltDown: InWindows.Contains(LeftAlt),
                ShiftDown: false,
                CtrlDown: false,
                // As the hook asks for it.
                WasDown: !isDown && Rules.PressWasSwallowed(key) && InWindows.Contains(key),
                _now));
            if (!result.Swallow)
            {
                if (isDown)
                {
                    InWindows.Add(key);
                }
                else
                {
                    InWindows.Remove(key);
                }
            }

            return result;
        }
    }

    private static KeyRules Switching(bool backward = false)
    {
        KeyRules rules = new();
        Down(rules, LeftAlt, alt: false);
        Down(rules, Tab, shift: backward);
        return rules;
    }

    private static KeyResult Swallowed(SwitchCommand command, char typed = '\0')
    {
        return new KeyResult(true, command, typed);
    }

    private static KeyResult Passed(SwitchCommand command = SwitchCommand.None)
    {
        return new KeyResult(false, command);
    }

    private static readonly KeyResult FreedStuckKey = new(false, SwitchCommand.None, FreedStuckKey: true);

    [TestMethod]
    public void AltTabOpensAndAltsReleaseSwitches()
    {
        KeyRules rules = new();

        Assert.AreEqual(Passed(), Down(rules, LeftAlt, alt: false));
        Assert.AreEqual(Swallowed(SwitchCommand.OpenForward), Down(rules, Tab));
        Assert.IsTrue(rules.IsSwitching);
        Assert.AreEqual(Swallowed(SwitchCommand.None), Up(rules, Tab));
        Assert.AreEqual(Passed(SwitchCommand.Switch), Up(rules, LeftAlt, alt: false));
        Assert.IsFalse(rules.IsSwitching);
    }

    [TestMethod]
    public void AltBacktickOpensWithTheFilterAndAltsReleaseSwitches()
    {
        KeyRules rules = new();

        Down(rules, LeftAlt, alt: false);
        Assert.AreEqual(Swallowed(SwitchCommand.OpenFilteredForward), Down(rules, Backtick));
        Assert.IsTrue(rules.IsSwitching);
        Assert.AreEqual(Swallowed(SwitchCommand.None), Up(rules, Backtick));
        Assert.AreEqual(Passed(SwitchCommand.Switch), Up(rules, LeftAlt, alt: false));
    }

    [TestMethod]
    public void AltShiftBacktickOpensWithTheFilterBackward()
    {
        KeyRules rules = new();
        Down(rules, LeftAlt, alt: false);

        Assert.AreEqual(Swallowed(SwitchCommand.OpenFilteredBack), Down(rules, Backtick, shift: true));
    }

    [TestMethod]
    public void EitherHotkeyMovesWhileSwitching()
    {
        KeyRules rules = Switching();

        Assert.AreEqual(Swallowed(SwitchCommand.Forward), Down(rules, Backtick));
        Up(rules, Backtick);
        Assert.AreEqual(Swallowed(SwitchCommand.Back), Down(rules, Backtick, shift: true));
        Up(rules, Backtick);
        Assert.AreEqual(Swallowed(SwitchCommand.Forward), Down(rules, Tab));
        Assert.IsTrue(rules.IsSwitching);
    }

    [TestMethod]
    public void TabMovesInASwitchOpenedWithTheOtherHotkey()
    {
        KeyRules rules = new();
        Down(rules, LeftAlt, alt: false);
        Down(rules, Backtick);
        Up(rules, Backtick);

        Assert.AreEqual(Swallowed(SwitchCommand.Forward), Down(rules, Tab));
        Up(rules, Tab);
        Assert.AreEqual(Swallowed(SwitchCommand.Back), Down(rules, Tab, shift: true));
    }

    [TestMethod]
    public void BacktickWithoutAltOrWithCtrlOrAnAltTheHookDidntSeePasses()
    {
        KeyRules rules = new();

        // Typed into the program, and Windows' Alt press missed: the program's own.
        Assert.AreEqual(Passed(), Down(rules, Backtick, alt: false));
        Assert.AreEqual(Passed(), Up(rules, Backtick, alt: false));
        Assert.AreEqual(Passed(), Down(rules, Backtick));
        Assert.AreEqual(Passed(), Up(rules, Backtick));

        // Ctrl+Alt is AltGr on some layouts, or another program's shortcut.
        Down(rules, LeftAlt, alt: false);
        Assert.AreEqual(Passed(), Down(rules, Backtick, ctrl: true));
        Assert.AreEqual(Passed(), Up(rules, Backtick));
        Assert.IsFalse(rules.IsSwitching);
    }

    [TestMethod]
    public void OtherHotkeysOpenAndAKeyTurnedOffStaysWindowsOrTheProgramsOwn()
    {
        KeyRules rules = new(Hotkey.Minus, Hotkey.None);
        Down(rules, LeftAlt, alt: false);

        Assert.AreEqual(Passed(), Down(rules, Tab));
        Assert.AreEqual(Passed(), Up(rules, Tab));
        Assert.AreEqual(Passed(), Down(rules, Backtick));
        Assert.AreEqual(Passed(), Up(rules, Backtick));
        Assert.AreEqual(Swallowed(SwitchCommand.OpenForward), Down(rules, Minus));
    }

    [TestMethod]
    public void TheHotkeysCanSwap()
    {
        KeyRules rules = new(Hotkey.Backtick, Hotkey.Tab);
        Down(rules, LeftAlt, alt: false);

        Assert.AreEqual(Swallowed(SwitchCommand.OpenFilteredForward), Down(rules, Tab));
        Up(rules, Tab);
        Up(rules, LeftAlt, alt: false);
        Down(rules, LeftAlt, alt: false);
        Assert.AreEqual(Swallowed(SwitchCommand.OpenForward), Down(rules, Backtick));
    }

    [TestMethod]
    public void NewHotkeysWorkAtOnceAndAnOpenSwitchGoesOn()
    {
        KeyRules rules = Switching();
        Up(rules, Tab);

        rules.SetHotkeys(Hotkey.Minus, Hotkey.Period);
        Assert.IsTrue(rules.IsSwitching);
        Assert.AreEqual(Swallowed(SwitchCommand.Forward), Down(rules, Minus));
        Up(rules, Minus);
        Assert.AreEqual(Passed(SwitchCommand.Switch), Up(rules, LeftAlt, alt: false));

        Down(rules, LeftAlt, alt: false);
        Assert.AreEqual(Passed(), Down(rules, Backtick));
        Assert.AreEqual(Passed(), Up(rules, Backtick));
        Assert.AreEqual(Swallowed(SwitchCommand.OpenFilteredForward), Down(rules, Period));
    }

    [TestMethod]
    public void AltShiftTabOpensBackward()
    {
        KeyRules rules = new();
        Down(rules, LeftAlt, alt: false);

        Assert.AreEqual(Swallowed(SwitchCommand.OpenBack), Down(rules, Tab, shift: true));
    }

    [TestMethod]
    public void AltTabWithAnAltPressTheHookDidntSeePasses()
    {
        KeyRules rules = new();

        // Windows' own switcher may be open: OmniTab stays out until Alt goes down again.
        Assert.AreEqual(Passed(), Down(rules, Tab));
        Assert.AreEqual(Passed(), Up(rules, Tab));
        Assert.IsFalse(rules.IsSwitching);
        Down(rules, LeftAlt, alt: false);
        Assert.AreEqual(Swallowed(SwitchCommand.OpenForward), Down(rules, Tab));
    }

    [TestMethod]
    public void TheRightAltWorksToo()
    {
        KeyRules rules = new();

        Assert.AreEqual(Passed(), Down(rules, VirtualKeys.RightAlt, alt: false));
        Assert.AreEqual(Swallowed(SwitchCommand.OpenForward), Down(rules, Tab));
        Assert.AreEqual(Passed(SwitchCommand.Switch), Up(rules, VirtualKeys.RightAlt, alt: false));
    }

    [TestMethod]
    [DataRow(VirtualKeys.LeftAlt, VirtualKeys.RightAlt)]
    [DataRow(VirtualKeys.RightAlt, VirtualKeys.LeftAlt)]
    public void TappingTheOtherAltWhileOneIsHeldKeepsSwitching(int heldAlt, int tappedAlt)
    {
        KeyRules rules = new();
        Down(rules, heldAlt, alt: false);
        Down(rules, Tab);
        Up(rules, Tab);

        Assert.AreEqual(Passed(), Down(rules, tappedAlt));
        Assert.AreEqual(Passed(), Up(rules, tappedAlt));
        Assert.IsTrue(rules.IsSwitching);
        Assert.AreEqual(Swallowed(SwitchCommand.Forward), Down(rules, Tab));
        Up(rules, Tab);
        Assert.AreEqual(Passed(SwitchCommand.Switch), Up(rules, heldAlt, alt: false));
        Assert.IsFalse(rules.IsSwitching);
    }

    [TestMethod]
    public void TabWithoutAltAndCtrlAltTabPass()
    {
        KeyRules rules = new();

        Assert.AreEqual(Passed(), Down(rules, Tab, alt: false));
        Assert.AreEqual(Passed(), Up(rules, Tab, alt: false));
        Assert.AreEqual(Passed(), Down(rules, Tab, ctrl: true));
        Assert.AreEqual(Passed(), Up(rules, Tab));
        Assert.IsFalse(rules.IsSwitching);
    }

    [TestMethod]
    [DataRow(Tab, false, SwitchCommand.Forward)]
    [DataRow(Tab, true, SwitchCommand.Back)]
    [DataRow(VirtualKeys.Left, false, SwitchCommand.Back)]
    [DataRow(VirtualKeys.Right, false, SwitchCommand.Forward)]
    [DataRow(VirtualKeys.Up, false, SwitchCommand.Up)]
    [DataRow(VirtualKeys.Down, false, SwitchCommand.Down)]
    public void TabAndTheArrowsMoveTheSelection(int key, bool shift, SwitchCommand expected)
    {
        KeyRules rules = Switching();

        Assert.AreEqual(Swallowed(expected), Down(rules, key, shift: shift));
        Assert.AreEqual(Swallowed(SwitchCommand.None), Up(rules, key));
        Assert.IsTrue(rules.IsSwitching);
    }

    [TestMethod]
    public void DeleteClosesOneWindowPerPress()
    {
        KeyRules rules = Switching();

        Assert.AreEqual(Swallowed(SwitchCommand.CloseWindow), Down(rules, VirtualKeys.Delete));
        Assert.AreEqual(Swallowed(SwitchCommand.None), Down(rules, VirtualKeys.Delete));
        Assert.AreEqual(Swallowed(SwitchCommand.None), Up(rules, VirtualKeys.Delete));
        Assert.IsTrue(rules.IsSwitching);
        Assert.AreEqual(Swallowed(SwitchCommand.CloseWindow), Down(rules, VirtualKeys.Delete));
    }

    [TestMethod]
    public void CtrlDeleteClosesNothing()
    {
        KeyRules rules = Switching();

        // Ctrl+Alt+Del while switching.
        Assert.AreEqual(Swallowed(SwitchCommand.None), Down(rules, VirtualKeys.Delete, ctrl: true));
        Assert.AreEqual(Swallowed(SwitchCommand.None), Up(rules, VirtualKeys.Delete));
        Assert.IsTrue(rules.IsSwitching);
    }

    [TestMethod]
    public void DeleteHeldSinceBeforeTheSwitcherClosesNothing()
    {
        KeyRules rules = new();
        Down(rules, VirtualKeys.Delete, alt: false);
        Down(rules, LeftAlt, alt: false);
        Down(rules, Tab);

        Assert.AreEqual(Passed(), Down(rules, VirtualKeys.Delete));
        Assert.AreEqual(Passed(), Up(rules, VirtualKeys.Delete));
    }

    [TestMethod]
    public void DeletePassesWhenNotSwitching()
    {
        KeyRules rules = new();

        Assert.AreEqual(Passed(), Down(rules, VirtualKeys.Delete, alt: false));
        Assert.AreEqual(Passed(), Up(rules, VirtualKeys.Delete, alt: false));
    }

    [TestMethod]
    public void HoldingTabKeepsMoving()
    {
        KeyRules rules = Switching();

        Assert.AreEqual(Swallowed(SwitchCommand.Forward), Down(rules, Tab));
        Assert.AreEqual(Swallowed(SwitchCommand.Forward), Down(rules, Tab));
        Assert.AreEqual(Swallowed(SwitchCommand.None), Up(rules, Tab));
    }

    [TestMethod]
    public void TheArrowsPassWhenNotSwitching()
    {
        KeyRules rules = new();

        Assert.AreEqual(Passed(), Down(rules, VirtualKeys.Left));
        Assert.AreEqual(Passed(), Up(rules, VirtualKeys.Left));
        Assert.AreEqual(Passed(), Down(rules, Escape));
        Assert.AreEqual(Passed(), Up(rules, Escape));
    }

    [TestMethod]
    public void EscCancelsAndTabOpensAgain()
    {
        KeyRules rules = Switching();

        Assert.AreEqual(Swallowed(SwitchCommand.Cancel), Down(rules, Escape));
        Assert.IsFalse(rules.IsSwitching);
        Assert.AreEqual(Swallowed(SwitchCommand.None), Up(rules, Escape));
        Assert.AreEqual(Swallowed(SwitchCommand.OpenForward), Down(rules, Tab));
        Assert.AreEqual(Passed(SwitchCommand.Switch), Up(rules, LeftAlt, alt: false));
    }

    [TestMethod]
    public void AltsReleaseAfterCancelDoesNothing()
    {
        KeyRules rules = Switching();
        Down(rules, Escape);

        Assert.AreEqual(Passed(), Up(rules, LeftAlt, alt: false));
    }

    [TestMethod]
    public void OtherKeysAreSwallowedWhileSwitching()
    {
        KeyRules rules = Switching();

        Assert.AreEqual(Swallowed(SwitchCommand.None), Down(rules, F4));
        Assert.AreEqual(Swallowed(SwitchCommand.None), Up(rules, F4));
        Assert.AreEqual(Swallowed(SwitchCommand.None), Down(rules, Period));
        Assert.AreEqual(Swallowed(SwitchCommand.None), Up(rules, Period));
        Assert.AreEqual(Passed(), Down(rules, LeftAlt));
        Assert.IsTrue(rules.IsSwitching);
    }

    [TestMethod]
    [DataRow(VirtualKeys.A, 'a')]
    [DataRow(VirtualKeys.Z, 'z')]
    [DataRow(VirtualKeys.Digit0, '0')]
    [DataRow(VirtualKeys.Digit0 + 9, '9')]
    [DataRow(VirtualKeys.NumPad0, '0')]
    [DataRow(VirtualKeys.NumPad0 + 9, '9')]
    [DataRow(VirtualKeys.Space, ' ')]
    public void LettersDigitsAndSpaceTypeWhileSwitching(int key, char typed)
    {
        KeyRules rules = Switching();

        Assert.AreEqual(Swallowed(SwitchCommand.Type, typed), Down(rules, key));
        Assert.AreEqual(Swallowed(SwitchCommand.None), Up(rules, key));
        Assert.IsTrue(rules.IsSwitching);
    }

    [TestMethod]
    public void ShiftStillTypesLowerCase()
    {
        KeyRules rules = Switching();

        Assert.AreEqual(Swallowed(SwitchCommand.Type, 'a'), Down(rules, LetterA, shift: true));
    }

    [TestMethod]
    public void LettersWithCtrlDontType()
    {
        KeyRules rules = Switching();

        Assert.AreEqual(Swallowed(SwitchCommand.None), Down(rules, LetterA, ctrl: true));
        Assert.AreEqual(Swallowed(SwitchCommand.None), Up(rules, LetterA));
        Assert.IsTrue(rules.IsSwitching);
    }

    [TestMethod]
    public void AHeldLetterOrBackspaceRepeats()
    {
        KeyRules rules = Switching();

        Assert.AreEqual(Swallowed(SwitchCommand.Type, 'a'), Down(rules, LetterA));
        Assert.AreEqual(Swallowed(SwitchCommand.Type, 'a'), Down(rules, LetterA));
        Assert.AreEqual(Swallowed(SwitchCommand.None), Up(rules, LetterA));
        Assert.AreEqual(Swallowed(SwitchCommand.Erase), Down(rules, VirtualKeys.Backspace));
        Assert.AreEqual(Swallowed(SwitchCommand.Erase), Down(rules, VirtualKeys.Backspace));
        Assert.AreEqual(Swallowed(SwitchCommand.None), Up(rules, VirtualKeys.Backspace));
    }

    [TestMethod]
    public void LettersDontTypeWithoutTheSwitcher()
    {
        KeyRules rules = new();
        Down(rules, LeftAlt, alt: false);

        Assert.AreEqual(Passed(), Down(rules, LetterA));
        Assert.AreEqual(Passed(), Up(rules, LetterA));
        Assert.AreEqual(Passed(), Down(rules, VirtualKeys.Backspace));
        Assert.AreEqual(Passed(), Up(rules, VirtualKeys.Backspace));
    }

    [TestMethod]
    public void ALetterHeldSinceBeforeAltTabDoesntType()
    {
        KeyRules rules = new();
        Down(rules, LeftAlt, alt: false);
        Assert.AreEqual(Passed(), Down(rules, LetterA));
        Assert.AreEqual(Swallowed(SwitchCommand.OpenForward), Down(rules, Tab));

        Assert.AreEqual(Passed(), Down(rules, LetterA));
        Assert.AreEqual(Passed(), Up(rules, LetterA));
        Assert.AreEqual(Swallowed(SwitchCommand.Type, 'a'), Down(rules, LetterA));
    }

    [TestMethod]
    [DataRow(VirtualKeys.LeftShift)]
    [DataRow(VirtualKeys.RightShift)]
    [DataRow(VirtualKeys.LeftControl)]
    [DataRow(VirtualKeys.RightControl)]
    [DataRow(VirtualKeys.LeftWindows)]
    [DataRow(VirtualKeys.RightWindows)]
    public void ModifiersPassWhileSwitching(int key)
    {
        KeyRules rules = Switching();

        Assert.AreEqual(Passed(), Down(rules, key));
        Assert.AreEqual(Passed(), Up(rules, key));
        Assert.IsTrue(rules.IsSwitching);
    }

    [TestMethod]
    public void AKeyPressedWhileSwitchingStaysSwallowedAfterAltsRelease()
    {
        KeyRules rules = Switching();

        Assert.AreEqual(Swallowed(SwitchCommand.None), Down(rules, F4));
        Assert.AreEqual(Passed(SwitchCommand.Switch), Up(rules, LeftAlt, alt: false));
        Assert.AreEqual(Swallowed(SwitchCommand.None), Down(rules, F4, alt: false));
        Assert.AreEqual(Swallowed(SwitchCommand.None), Up(rules, F4, alt: false));
        Assert.AreEqual(Passed(), Down(rules, F4, alt: false));
    }

    [TestMethod]
    public void AfterAClickTabWithAltHeldOpensAgain()
    {
        KeyRules rules = Switching();

        rules.EndSwitch();

        Assert.IsFalse(rules.IsSwitching);
        Assert.AreEqual(Passed(), Down(rules, LetterA));
        Assert.AreEqual(Passed(), Up(rules, LetterA));
        Assert.AreEqual(Swallowed(SwitchCommand.None), Up(rules, Tab));
        Assert.AreEqual(Swallowed(SwitchCommand.OpenForward), Down(rules, Tab));
        Assert.AreEqual(Passed(SwitchCommand.Switch), Up(rules, LeftAlt, alt: false));
    }

    [TestMethod]
    public void AltsReleaseAfterAClickDoesNothing()
    {
        KeyRules rules = Switching();

        rules.EndSwitch();

        Assert.AreEqual(Passed(), Up(rules, LeftAlt, alt: false));
        Assert.AreEqual(Nothing, rules.OnAltCheck(altDown: false));
    }

    [TestMethod]
    public void TabsReleaseAfterAltsIsStillSwallowed()
    {
        KeyRules rules = Switching();

        Assert.AreEqual(Passed(SwitchCommand.Switch), Up(rules, LeftAlt, alt: false));
        Assert.AreEqual(Swallowed(SwitchCommand.None), Up(rules, Tab, alt: false));
    }

    [TestMethod]
    public void AReleaseWhosePressPassedIsPassed()
    {
        KeyRules rules = new();

        // The arrow went down before the switcher opened, so the program in front saw it.
        Down(rules, VirtualKeys.Right, alt: false);
        Down(rules, LeftAlt, alt: false);
        Down(rules, Tab);

        Assert.AreEqual(Passed(), Up(rules, VirtualKeys.Right));
    }

    [TestMethod]
    public void AKeyHeldSinceBeforeTheSwitcherKeepsPassing()
    {
        KeyRules rules = new();
        Down(rules, VirtualKeys.Right, alt: false);
        Down(rules, LeftAlt, alt: false);
        Down(rules, Tab);

        // Its repeats don't move the selection: Windows saw its press, so it must see the rest.
        Assert.AreEqual(Passed(), Down(rules, VirtualKeys.Right));
        Assert.AreEqual(Passed(), Up(rules, VirtualKeys.Right));
        Assert.AreEqual(Swallowed(SwitchCommand.Forward), Down(rules, VirtualKeys.Right));
    }

    [TestMethod]
    public void HoldingEscAfterCancelStaysSwallowed()
    {
        KeyRules rules = Switching();

        Assert.AreEqual(Swallowed(SwitchCommand.Cancel), Down(rules, Escape));
        Assert.AreEqual(Swallowed(SwitchCommand.None), Down(rules, Escape));
        Assert.AreEqual(Swallowed(SwitchCommand.None), Up(rules, Escape));
        Assert.AreEqual(Passed(), Down(rules, Escape));
    }

    [TestMethod]
    public void HoldingTabAfterAltsReleaseStaysSwallowed()
    {
        KeyRules rules = Switching();

        Assert.AreEqual(Passed(SwitchCommand.Switch), Up(rules, LeftAlt, alt: false));
        Assert.AreEqual(Swallowed(SwitchCommand.None), Down(rules, Tab, alt: false));
        Assert.AreEqual(Swallowed(SwitchCommand.None), Up(rules, Tab, alt: false));
        Assert.AreEqual(Passed(), Down(rules, Tab, alt: false));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void TabIsntStuckAfterAltTabOutOfAnAdministratorWindow(bool altReleasedFirst)
    {
        PcKeys keys = new();
        keys.SwitchToAdministratorWindow();

        // The hook misses both presses there, then sees keys again with Windows' switcher in front.
        keys.DownMissed(LeftAlt);
        keys.DownMissed(Tab);
        if (altReleasedFirst)
        {
            keys.Up(LeftAlt);
        }

        Assert.AreEqual(FreedStuckKey, keys.Up(Tab));
        Assert.IsFalse(keys.InWindows.Contains(Tab), "Tab is stuck down in Windows");
    }

    [TestMethod]
    public void AHeldTabIsntStuckWhenItRepeatsInWindowsSwitcher()
    {
        PcKeys keys = new();
        keys.SwitchToAdministratorWindow();
        keys.DownMissed(LeftAlt);
        keys.DownMissed(Tab);

        keys.Down(Tab);

        Assert.AreEqual(FreedStuckKey, keys.Up(Tab));
        Assert.IsFalse(keys.InWindows.Contains(Tab), "Tab is stuck down in Windows");
    }

    [TestMethod]
    public void AKeyIsntStuckWhenTheHookAnsweredItsPressTooLate()
    {
        PcKeys keys = new();
        keys.Down(LeftAlt);
        Assert.AreEqual(Swallowed(SwitchCommand.OpenForward), keys.Down(Tab));

        // Past its time limit Windows goes on without the hook's answer.
        keys.InWindows.Add(Tab);

        Assert.AreEqual(FreedStuckKey, keys.Up(Tab));
    }

    [TestMethod]
    public void TabWorksAtOnceAfterComingBackFromAnAdministratorWindow()
    {
        PcKeys keys = new();
        keys.SwitchToAdministratorWindow();

        // Back with a click, which the hook doesn't see.
        keys.Wait(5000);

        Assert.AreEqual(Passed(), keys.Down(Tab));
        Assert.AreEqual(Passed(), keys.Up(Tab));
    }

    [TestMethod]
    public void EnterEndsTheNextSearchAfterASearchIntoAnAdministratorWindow()
    {
        PcKeys keys = new();
        Search(keys);
        Assert.AreEqual(Swallowed(SwitchCommand.Enter), keys.Down(VirtualKeys.Enter));
        keys.UpMissed(VirtualKeys.Enter);
        keys.Wait(5000);

        Search(keys);

        Assert.AreEqual(Swallowed(SwitchCommand.Enter), keys.Down(VirtualKeys.Enter));

        static void Search(PcKeys keys)
        {
            keys.Down(LeftAlt);
            keys.Down(Tab);
            keys.Up(Tab);
            keys.Down(LetterA);
            keys.Up(LetterA);
            keys.Up(LeftAlt);
        }
    }

    [TestMethod]
    public void EnterSwitchesAfterAnEnterThatStartedAnAdministratorProgram()
    {
        PcKeys keys = new();
        Assert.AreEqual(Passed(), keys.Down(VirtualKeys.Enter));
        keys.UpMissed(VirtualKeys.Enter);
        keys.Wait(5000);

        keys.Down(LeftAlt);
        keys.Down(Tab);

        Assert.AreEqual(Swallowed(SwitchCommand.Enter), keys.Down(VirtualKeys.Enter));
    }

    [TestMethod]
    [DataRow(1900, true)]
    [DataRow(2100, false)]
    public void ASwallowedKeysPressCountsAsARepeatForTwoSeconds(int wait, bool swallowed)
    {
        PcKeys keys = new();
        keys.Down(LeftAlt);
        keys.Down(Tab);
        keys.Up(LeftAlt);

        // Each repeat starts the two seconds again, also for a key held much longer.
        for (int i = 0; i < 5; i++)
        {
            keys.Wait(900);
            Assert.AreEqual(Swallowed(SwitchCommand.None), keys.Down(Tab));
        }

        keys.Wait(wait);
        Assert.AreEqual(swallowed, keys.Down(Tab).Swallow);
    }

    [TestMethod]
    public void AVeryLateRepeatOfDeleteClosesNoSecondWindow()
    {
        PcKeys keys = new();
        keys.Down(LeftAlt);
        keys.Down(Tab);
        keys.Up(Tab);
        Assert.AreEqual(Swallowed(SwitchCommand.CloseWindow), keys.Down(VirtualKeys.Delete));

        keys.Wait(5000);

        Assert.AreEqual(Swallowed(SwitchCommand.None), keys.Down(VirtualKeys.Delete));
        keys.Up(VirtualKeys.Delete);
        Assert.AreEqual(Swallowed(SwitchCommand.CloseWindow), keys.Down(VirtualKeys.Delete));
    }

    [TestMethod]
    public void DeleteWorksInAProgramAfterTheHookMissedItsReleaseInTheSwitcher()
    {
        PcKeys keys = new();
        keys.Down(LeftAlt);
        keys.Down(Tab);
        keys.Up(Tab);
        keys.Down(VirtualKeys.Delete);
        keys.Up(LeftAlt);
        keys.UpMissed(VirtualKeys.Delete);
        keys.Wait(5000);

        Assert.AreEqual(Passed(), keys.Down(VirtualKeys.Delete));
        Assert.AreEqual(Passed(), keys.Up(VirtualKeys.Delete));
    }

    [TestMethod]
    public void DeleteInTheSwitcherNeverReachesTheProgramAfterTheHookMissedItsRelease()
    {
        PcKeys keys = new();
        Assert.AreEqual(Passed(), keys.Down(VirtualKeys.Delete));
        keys.UpMissed(VirtualKeys.Delete);
        keys.Wait(5000);

        keys.Down(LeftAlt);
        keys.Down(Tab);

        Assert.AreEqual(Swallowed(SwitchCommand.CloseWindow), keys.Down(VirtualKeys.Delete));
    }

    [TestMethod]
    public void AHeldKeyAnotherProgramsHookSwallowsKeepsPassing()
    {
        PcKeys keys = new();
        Assert.AreEqual(Passed(), keys.Down(LetterA));

        // A program that remaps keys swallowed it after OmniTab, and must get its release.
        keys.InWindows.Remove(LetterA);
        keys.Down(LeftAlt);
        keys.Down(Tab);

        Assert.AreEqual(Passed(), keys.Down(LetterA));
        keys.InWindows.Remove(LetterA);
        Assert.AreEqual(Passed(), keys.Up(LetterA));
    }

    // Switching, with "a" typed and Alt released: the switcher stays open.
    private static KeyRules Typed()
    {
        KeyRules rules = Switching();
        Down(rules, LetterA);
        Up(rules, LetterA);
        Up(rules, Tab);
        Up(rules, LeftAlt, alt: false);
        return rules;
    }

    [TestMethod]
    public void OnceTypedAltsReleaseDoesntSwitch()
    {
        KeyRules rules = Switching();

        Assert.IsFalse(rules.HasTyped);
        Assert.AreEqual(Swallowed(SwitchCommand.Type, 'a'), Down(rules, LetterA));
        Assert.IsTrue(rules.HasTyped);
        Assert.AreEqual(Passed(), Up(rules, LeftAlt, alt: false));
        Assert.IsTrue(rules.IsSwitching);
    }

    [TestMethod]
    public void BackspaceAloneDoesntKeepItOpen()
    {
        KeyRules rules = Switching();

        Assert.AreEqual(Swallowed(SwitchCommand.Erase), Down(rules, VirtualKeys.Backspace));
        Assert.IsFalse(rules.HasTyped);
        Assert.AreEqual(Passed(SwitchCommand.Switch), Up(rules, LeftAlt, alt: false));
    }

    [TestMethod]
    [DataRow(LetterB, false, SwitchCommand.Type)]
    [DataRow(VirtualKeys.Space, false, SwitchCommand.Type)]
    [DataRow(VirtualKeys.Backspace, false, SwitchCommand.Erase)]
    [DataRow(Tab, false, SwitchCommand.Forward)]
    [DataRow(Tab, true, SwitchCommand.Back)]
    [DataRow(VirtualKeys.Left, false, SwitchCommand.Back)]
    [DataRow(VirtualKeys.Right, false, SwitchCommand.Forward)]
    [DataRow(VirtualKeys.Up, false, SwitchCommand.Up)]
    [DataRow(VirtualKeys.Down, false, SwitchCommand.Down)]
    [DataRow(VirtualKeys.Delete, false, SwitchCommand.CloseWindow)]
    [DataRow(F4, false, SwitchCommand.None)]
    public void OnceTypedKeysKeepTheirMeaningWithoutAlt(int key, bool shift, SwitchCommand expected)
    {
        KeyRules rules = Typed();

        KeyResult result = Down(rules, key, alt: false, shift);

        Assert.IsTrue(result.Swallow);
        Assert.AreEqual(expected, result.Command);
        Assert.AreEqual(Swallowed(SwitchCommand.None), Up(rules, key, alt: false));
        Assert.IsTrue(rules.IsSwitching);
    }

    [TestMethod]
    [DataRow(VirtualKeys.LeftShift)]
    [DataRow(VirtualKeys.LeftControl)]
    [DataRow(VirtualKeys.LeftWindows)]
    public void OnceTypedModifiersStillPass(int key)
    {
        KeyRules rules = Typed();

        Assert.AreEqual(Passed(), Down(rules, key, alt: false));
        Assert.AreEqual(Passed(), Up(rules, key, alt: false));
    }

    [TestMethod]
    public void OnceTypedEnterSwitches()
    {
        KeyRules rules = Typed();

        Assert.AreEqual(Swallowed(SwitchCommand.Enter), Down(rules, VirtualKeys.Enter, alt: false));
        Assert.IsFalse(rules.IsSwitching);
        Assert.IsFalse(rules.HasTyped);
        Assert.AreEqual(Swallowed(SwitchCommand.None), Up(rules, VirtualKeys.Enter, alt: false));
        Assert.AreEqual(Passed(), Down(rules, LetterA, alt: false));
    }

    [TestMethod]
    public void OnceTypedEscCancels()
    {
        KeyRules rules = Typed();

        Assert.AreEqual(Swallowed(SwitchCommand.Cancel), Down(rules, Escape, alt: false));
        Assert.IsFalse(rules.IsSwitching);
        Assert.AreEqual(Swallowed(SwitchCommand.None), Up(rules, Escape, alt: false));
        Assert.AreEqual(Passed(), Down(rules, LetterA, alt: false));
    }

    [TestMethod]
    public void EnterSwitchesInAPlainAltTab()
    {
        KeyRules rules = Switching();

        Assert.AreEqual(Swallowed(SwitchCommand.Enter), Down(rules, VirtualKeys.Enter));
        Assert.AreEqual(Passed(), Up(rules, LeftAlt, alt: false));
    }

    [TestMethod]
    public void EnterPassesWhenNotSwitching()
    {
        KeyRules rules = new();

        Assert.AreEqual(Passed(), Down(rules, VirtualKeys.Enter, alt: false));
        Assert.AreEqual(Passed(), Up(rules, VirtualKeys.Enter, alt: false));
    }

    [TestMethod]
    public void AHeldEnterDoesntEndTheNextSwitch()
    {
        KeyRules rules = Switching();
        Assert.AreEqual(Swallowed(SwitchCommand.Enter), Down(rules, VirtualKeys.Enter));

        // Alt is still held: Tab opens again while Enter repeats.
        Assert.AreEqual(Swallowed(SwitchCommand.OpenForward), Down(rules, Tab));
        Assert.AreEqual(Swallowed(SwitchCommand.None), Down(rules, VirtualKeys.Enter));
        Assert.IsTrue(rules.IsSwitching);
        Assert.AreEqual(Swallowed(SwitchCommand.None), Up(rules, VirtualKeys.Enter));
        Assert.AreEqual(Swallowed(SwitchCommand.Enter), Down(rules, VirtualKeys.Enter));
    }

    [TestMethod]
    public void OnceTypedANewAltPressGetsAHarmlessKeyAndItsReleaseDoesNothing()
    {
        KeyRules rules = Typed();

        Assert.AreEqual(new KeyResult(false, SwitchCommand.None, NeedsHarmlessKey: true), Down(rules, LeftAlt, alt: false));
        Assert.AreEqual(Passed(), Down(rules, LeftAlt));
        Assert.AreEqual(Swallowed(SwitchCommand.Forward), Down(rules, Tab));
        Assert.AreEqual(Swallowed(SwitchCommand.None), Up(rules, Tab));
        Assert.AreEqual(Passed(), Up(rules, LeftAlt, alt: false));
        Assert.IsTrue(rules.IsSwitching);
    }

    [TestMethod]
    public void BeforeTypingAnotherAltPressGetsNoHarmlessKey()
    {
        KeyRules rules = Switching();

        Assert.AreEqual(Passed(), Down(rules, VirtualKeys.RightAlt));
        Assert.AreEqual(Passed(), Up(rules, VirtualKeys.RightAlt));
    }

    [TestMethod]
    public void OnceTypedAnotherWindowInFrontCancels()
    {
        KeyRules rules = Typed();

        Assert.AreEqual(SwitchCommand.CancelFrontChanged, rules.OnFrontChanged(previousStillShows: true));
        Assert.IsFalse(rules.IsSwitching);
        Assert.IsFalse(rules.HasTyped);
        Assert.AreEqual(Passed(), Down(rules, LetterB, alt: false));
        Assert.AreEqual(SwitchCommand.None, rules.OnFrontChanged(previousStillShows: true));
    }

    [TestMethod]
    public void OnceTypedTheWindowInFrontClosingDoesntCancel()
    {
        KeyRules rules = Typed();

        Assert.AreEqual(SwitchCommand.None, rules.OnFrontChanged(previousStillShows: false));
        Assert.IsTrue(rules.IsSwitching);
        Assert.AreEqual(Swallowed(SwitchCommand.Type, 'b'), Down(rules, LetterB, alt: false));
    }

    [TestMethod]
    public void BeforeTypingAnotherWindowInFrontChangesNothing()
    {
        KeyRules rules = Switching();

        Assert.AreEqual(SwitchCommand.None, rules.OnFrontChanged(previousStillShows: true));
        Assert.IsTrue(rules.IsSwitching);
        Assert.AreEqual(Passed(SwitchCommand.Switch), Up(rules, LeftAlt, alt: false));
    }

    [TestMethod]
    public void AClickEndsATypedSwitch()
    {
        KeyRules rules = Typed();

        rules.EndSwitch();

        Assert.IsFalse(rules.IsSwitching);
        Assert.IsFalse(rules.HasTyped);
        Assert.AreEqual(Passed(), Down(rules, LetterB, alt: false));
    }

    [TestMethod]
    public void TheNextSwitchStartsUntyped()
    {
        KeyRules rules = Switching();
        Down(rules, LetterA);
        Down(rules, Escape);

        Assert.AreEqual(Swallowed(SwitchCommand.OpenForward), Down(rules, Tab));
        Assert.IsFalse(rules.HasTyped);
        Assert.AreEqual(Passed(SwitchCommand.Switch), Up(rules, LeftAlt, alt: false));
    }

    [TestMethod]
    public void OnceTypedTheAltCheckDoesntCancel()
    {
        KeyRules rules = Typed();

        Assert.AreEqual(Nothing, rules.OnAltCheck(altDown: false));
        Assert.IsTrue(rules.IsSwitching);
    }

    private static readonly AltCheckResult Nothing = new(SwitchCommand.None, HookMissedAlt: false);
    private static readonly AltCheckResult HookMissedAlt = new(SwitchCommand.None, HookMissedAlt: true);

    [TestMethod]
    public void AltLostWhileSwitchingCancels()
    {
        KeyRules rules = Switching();

        Assert.AreEqual(Nothing, rules.OnAltCheck(altDown: true));
        Assert.AreEqual(new AltCheckResult(SwitchCommand.CancelAltLost, false), rules.OnAltCheck(altDown: false));
        Assert.IsFalse(rules.IsSwitching);
        Assert.AreEqual(Nothing, rules.OnAltCheck(altDown: false));
    }

    [TestMethod]
    public void TheAltCheckDoesNothingWhenAltIsUpOrSeen()
    {
        KeyRules rules = new();
        Assert.AreEqual(Nothing, rules.OnAltCheck(altDown: false));

        Down(rules, VirtualKeys.RightAlt, alt: false);
        Assert.AreEqual(Nothing, rules.OnAltCheck(altDown: true));
    }

    [TestMethod]
    public void AnAltPressTheHookMissedIsReportedOncePerPress()
    {
        KeyRules rules = new();

        Assert.AreEqual(HookMissedAlt, rules.OnAltCheck(altDown: true));
        Assert.AreEqual(Nothing, rules.OnAltCheck(altDown: true));
        Assert.AreEqual(Nothing, rules.OnAltCheck(altDown: false));
        Assert.AreEqual(HookMissedAlt, rules.OnAltCheck(altDown: true));
    }

    [TestMethod]
    public void AnAltPressSeenAfterTheReportStopsIt()
    {
        KeyRules rules = new();
        rules.OnAltCheck(altDown: true);

        // The hook was installed again, Alt went up and down between two checks.
        Up(rules, LeftAlt, alt: false);
        Down(rules, LeftAlt, alt: false);
        Assert.AreEqual(Nothing, rules.OnAltCheck(altDown: true));
        Assert.AreEqual(Swallowed(SwitchCommand.OpenForward), Down(rules, Tab));
    }

    [TestMethod]
    public void AnAltReleaseTheHookMissedIsForgottenOnceAltIsUp()
    {
        KeyRules rules = new();

        // Alt went down, then up where the hook couldn't see it (lock screen).
        Down(rules, LeftAlt, alt: false);
        Assert.AreEqual(Nothing, rules.OnAltCheck(altDown: false));

        // The hook is gone by the next press.
        Assert.AreEqual(HookMissedAlt, rules.OnAltCheck(altDown: true));
        Assert.AreEqual(Passed(), Down(rules, Tab));
    }

    [TestMethod]
    public void AnAltReleaseTheHookMissedDoesntKeepTheNextSwitchOpen()
    {
        KeyRules rules = new();

        // Left Alt went up where the hook couldn't see it; the Alt check forgets it.
        Down(rules, LeftAlt, alt: false);
        rules.OnAltCheck(altDown: false);

        Down(rules, VirtualKeys.RightAlt, alt: false);
        Down(rules, Tab);
        Assert.AreEqual(Passed(SwitchCommand.Switch), Up(rules, VirtualKeys.RightAlt, alt: false));
    }

    // Long random key sequences, including keys the hook never sees and Alt checks at any
    // moment, against the rules that keep the keyboard usable: these two, and no key stays down
    // in Windows once released.
    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(3)]
    public void AltIsNeverSwallowedAndEachKeyGoesOneWayFromPressToRelease(int seed)
    {
        int[] keys =
        [
            VirtualKeys.LeftAlt, VirtualKeys.RightAlt, VirtualKeys.Shift, VirtualKeys.Control, Tab, Escape,
            VirtualKeys.Left, VirtualKeys.Up, VirtualKeys.Right, VirtualKeys.Down, VirtualKeys.Delete, LetterA, F4, VirtualKeys.LeftWindows,
            VirtualKeys.LeftShift, VirtualKeys.RightControl, VirtualKeys.Backspace, VirtualKeys.Space, VirtualKeys.NumPad0,
            VirtualKeys.Enter, Backtick,
        ];
        Random random = new(seed);
        KeyRules rules = new();
        HashSet<int> held = [];

        // For each key the hook saw go down and not yet up: whether its first press was swallowed.
        Dictionary<int, bool> wayOfHeldKey = [];

        // The keys Windows has down, and when the hook last saw each key.
        HashSet<int> inWindows = [];
        Dictionary<int, long> lastSeen = [];
        long now = 100_000;
        int freed = 0;

        for (int step = 0; step < 20_000; step++)
        {
            int key = keys[random.Next(keys.Length)];
            now += random.Next(150);

            // Now and then an Alt check, a click on a tile, another window in front, or a key the
            // hook doesn't see (lock screen).
            int roll = random.Next(20);
            if (roll == 0)
            {
                bool typedBefore = rules.HasTyped;
                AltCheckResult check = rules.OnAltCheck(held.Contains(VirtualKeys.LeftAlt) || held.Contains(VirtualKeys.RightAlt));
                Assert.IsFalse(check.Command == SwitchCommand.CancelAltLost && typedBefore, $"the Alt check ended a typed switch at step {step}");
                continue;
            }

            if (roll == 2)
            {
                rules.EndSwitch();
                continue;
            }

            if (roll == 3)
            {
                bool typedBefore = rules.HasTyped;
                SwitchCommand command = rules.OnFrontChanged(previousStillShows: random.Next(2) == 0);
                Assert.IsTrue(command == SwitchCommand.None || typedBefore, $"another window in front ended an untyped switch at step {step}");
                continue;
            }

            // A held key mostly goes up, sometimes repeats, never more than 1 s after its last event.
            long sinceSeen = now - lastSeen.GetValueOrDefault(key);
            bool isDown = !held.Contains(key) || (sinceSeen <= 1000 && random.Next(4) == 0);
            if (isDown)
            {
                held.Add(key);
            }
            else
            {
                held.Remove(key);
            }

            bool wasInWindows = inWindows.Contains(key);
            if (roll == 1)
            {
                Record(key, isDown);
                continue;
            }

            bool wasSwitching = rules.IsSwitching;
            bool wasTyped = rules.HasTyped;

            // A press long after a release the hook missed is a new one, but for a swallowed Delete's while switching.
            if (isDown && sinceSeen > 2000 && !(wasSwitching && key == VirtualKeys.Delete && wayOfHeldKey.GetValueOrDefault(key)))
            {
                wayOfHeldKey.Remove(key);
            }

            lastSeen[key] = now;
            bool wasHeld = wayOfHeldKey.ContainsKey(key);
            KeyResult result = rules.OnKey(new KeyEvent(
                key,
                isDown,
                AltDown: held.Contains(VirtualKeys.LeftAlt) || held.Contains(VirtualKeys.RightAlt),
                ShiftDown: held.Contains(VirtualKeys.Shift) || held.Contains(VirtualKeys.LeftShift),
                CtrlDown: held.Contains(VirtualKeys.Control) || held.Contains(VirtualKeys.RightControl),
                WasDown: !isDown && rules.PressWasSwallowed(key) && wasInWindows,
                now));
            if (!result.Swallow)
            {
                Record(key, isDown);
            }

            Assert.IsTrue(isDown || !inWindows.Contains(key), $"key {key} stuck down in Windows at step {step}");
            freed += result.FreedStuckKey ? 1 : 0;

            if (key is VirtualKeys.LeftAlt or VirtualKeys.RightAlt)
            {
                Assert.IsFalse(result.Swallow, $"Alt swallowed at step {step}");
            }
            else if (wayOfHeldKey.TryGetValue(key, out bool swallowed))
            {
                // One way, but for the release of a key Windows has down.
                bool frees = swallowed && !isDown && wasInWindows;
                Assert.AreEqual(swallowed && !frees, result.Swallow, $"key {key} changed its way at step {step}");
                Assert.AreEqual(frees, result.FreedStuckKey, $"key {key} reported wrongly as freed or not at step {step}");
                if (!isDown)
                {
                    wayOfHeldKey.Remove(key);
                }
            }
            else if (isDown)
            {
                wayOfHeldKey[key] = result.Swallow;
            }
            else
            {
                Assert.IsFalse(result.Swallow, $"release without a press swallowed at step {step}");
            }

            // A window closes only at a fresh press, never with Ctrl (Ctrl+Alt+Del).
            if (result.Command == SwitchCommand.CloseWindow)
            {
                Assert.IsFalse(wasHeld, $"a repeat closed a window at step {step}");
                Assert.IsFalse(held.Contains(VirtualKeys.Control) || held.Contains(VirtualKeys.RightControl), $"Ctrl+Delete closed a window at step {step}");
            }

            // Typing carries its character, never with Ctrl; nothing else carries one.
            if (result.Command == SwitchCommand.Type)
            {
                Assert.AreNotEqual('\0', result.Typed, $"typed nothing at step {step}");
                Assert.IsFalse(held.Contains(VirtualKeys.Control) || held.Contains(VirtualKeys.RightControl), $"Ctrl+letter typed at step {step}");
            }
            else
            {
                Assert.AreEqual('\0', result.Typed, $"{result.Command} carried a character at step {step}");
            }

            // The harmless key goes only with a fresh Alt press in a typed switch.
            if (result.NeedsHarmlessKey)
            {
                Assert.IsTrue(key is VirtualKeys.LeftAlt or VirtualKeys.RightAlt && isDown && wasTyped, $"a harmless key for {key} at step {step}");
            }

            // Once typed, Alt's release never switches: only Enter, Esc, a click or another window in front end it.
            if (result.Command == SwitchCommand.Switch)
            {
                Assert.IsFalse(wasTyped, $"Alt's release switched after typing at step {step}");
            }

            bool opens = SwitchCommands.Opens(result.Command);
            if (opens)
            {
                Assert.IsFalse(wasSwitching, $"opened twice at step {step}");
            }
            else if (result.Command != SwitchCommand.None)
            {
                Assert.IsTrue(wasSwitching, $"{result.Command} while not switching at step {step}");
            }
        }

        Assert.IsGreaterThan(0, freed, "no key Windows had down after a swallowed press came up");

        void Record(int key, bool isDown)
        {
            if (isDown)
            {
                inWindows.Add(key);
            }
            else
            {
                inWindows.Remove(key);
            }
        }
    }
}
