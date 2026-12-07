namespace OmniTab.Core;

/// <summary>The virtual-key codes the switcher uses (WinUser.h).</summary>
public static class VirtualKeys
{
    public const int Tab = 0x09;

    /// <summary>Either Shift key. The keyboard hook reports LeftShift or RightShift instead.</summary>
    public const int Shift = 0x10;

    /// <summary>Either Ctrl key. The keyboard hook reports LeftControl or RightControl instead.</summary>
    public const int Control = 0x11;

    /// <summary>Either Alt key. The keyboard hook reports LeftAlt or RightAlt instead.</summary>
    public const int Alt = 0x12;

    public const int Escape = 0x1B;
    public const int Left = 0x25;
    public const int Up = 0x26;
    public const int Right = 0x27;
    public const int Down = 0x28;
    public const int Delete = 0x2E;
    public const int LeftWindows = 0x5B;
    public const int RightWindows = 0x5C;
    public const int LeftShift = 0xA0;
    public const int RightShift = 0xA1;
    public const int LeftControl = 0xA2;
    public const int RightControl = 0xA3;
    public const int LeftAlt = 0xA4;
    public const int RightAlt = 0xA5;
}
