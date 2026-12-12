namespace OmniTab.Core;

/// <summary>The virtual-key codes the switcher uses (WinUser.h).</summary>
public static class VirtualKeys
{
    public const int Backspace = 0x08;
    public const int Tab = 0x09;

    /// <summary>Both Enter keys: the number pad's has the same code.</summary>
    public const int Enter = 0x0D;

    /// <summary>Either Shift key. The keyboard hook reports LeftShift or RightShift instead.</summary>
    public const int Shift = 0x10;

    /// <summary>Either Ctrl key. The keyboard hook reports LeftControl or RightControl instead.</summary>
    public const int Control = 0x11;

    /// <summary>Either Alt key. The keyboard hook reports LeftAlt or RightAlt instead.</summary>
    public const int Alt = 0x12;

    public const int Escape = 0x1B;
    public const int Space = 0x20;
    public const int Left = 0x25;
    public const int Up = 0x26;
    public const int Right = 0x27;
    public const int Down = 0x28;
    public const int Delete = 0x2E;

    /// <summary>The top row's 0; 1 to 9 follow it.</summary>
    public const int Digit0 = 0x30;

    /// <summary>
    /// A; B to Z follow it. The Korean layout's letter keys give these too, also in Hangul
    /// mode: Hangul comes later, from the IME (general knowledge; the owner's test checks it).
    /// </summary>
    public const int A = 0x41;

    public const int Z = 0x5A;
    public const int LeftWindows = 0x5B;
    public const int RightWindows = 0x5C;

    /// <summary>The number pad's 0 (with Num Lock on); 1 to 9 follow it.</summary>
    public const int NumPad0 = 0x60;

    public const int LeftShift = 0xA0;
    public const int RightShift = 0xA1;
    public const int LeftControl = 0xA2;
    public const int RightControl = 0xA3;
    public const int LeftAlt = 0xA4;
    public const int RightAlt = 0xA5;
}
