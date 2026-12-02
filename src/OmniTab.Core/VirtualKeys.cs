namespace OmniTab.Core;

/// <summary>The virtual-key codes the switcher uses (WinUser.h).</summary>
public static class VirtualKeys
{
    public const int Tab = 0x09;
    public const int Shift = 0x10;
    public const int Control = 0x11;

    /// <summary>Either Alt key. The keyboard hook reports LeftAlt or RightAlt instead.</summary>
    public const int Alt = 0x12;

    public const int Escape = 0x1B;
    public const int Left = 0x25;
    public const int Up = 0x26;
    public const int Right = 0x27;
    public const int Down = 0x28;
    public const int LeftAlt = 0xA4;
    public const int RightAlt = 0xA5;
}
