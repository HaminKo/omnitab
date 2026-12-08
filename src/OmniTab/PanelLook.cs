using System;
using System.IO;
using System.Security;
using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;
using OmniTab.Core;

namespace OmniTab;

/// <summary>
/// The panels' look for one Alt+Tab: their background (<see cref="Settings.Background"/>) and
/// light or dark colours (<see cref="Settings.Colours"/>; Windows' mode as it is now when they
/// follow Windows). Made at each Alt+Tab, so a changed accent colour or mode shows at the next.
/// </summary>
internal sealed class PanelLook
{
    // Windows' mode, the taskbar's: SystemUsesLightTheme, 1 for light. The app mode
    // (AppsUseLightTheme) isn't followed: Windows' own Alt+Tab likely follows the taskbar's.
    private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private const string LightValue = "SystemUsesLightTheme";

    // 90 %: at 80 % the text of the window behind showed through clearly enough to distract.
    private const byte SeeThroughAlpha = 0xE6;

    // Windows 11's dark and light surfaces.
    private static readonly Color DarkPanel = Color.FromRgb(0x20, 0x20, 0x20);
    private static readonly Color LightPanel = Color.FromRgb(0xF3, 0xF3, 0xF3);

    // Dark: white over the panel; light: black, a little less of it, as black on light shows more.
    private static readonly Brush DarkText = Frozen(Colors.White);
    private static readonly Brush LightText = Frozen(Color.FromRgb(0x1B, 0x1B, 0x1B));
    private static readonly Brush DarkHoveredTile = Frozen(Color.FromArgb(0x10, 0xFF, 0xFF, 0xFF));
    private static readonly Brush LightHoveredTile = Frozen(Color.FromArgb(0x0A, 0x00, 0x00, 0x00));
    private static readonly Brush DarkSelectedTile = Frozen(Color.FromArgb(0x18, 0xFF, 0xFF, 0xFF));
    private static readonly Brush LightSelectedTile = Frozen(Color.FromArgb(0x12, 0x00, 0x00, 0x00));
    private static readonly Brush DarkSlot = Frozen(Color.FromArgb(0x30, 0xFF, 0xFF, 0xFF));
    private static readonly Brush LightSlot = Frozen(Color.FromArgb(0x20, 0x00, 0x00, 0x00));

    // Windows 11's red behind a title bar's X under the mouse, with the X white, dark or light.
    private static readonly Brush CloseRed = Frozen(Color.FromRgb(0xC4, 0x2B, 0x1C));
    private static readonly Brush CloseOnRed = Frozen(Colors.White);

    public PanelLook(PanelBackground background, bool light)
    {
        Background = background;
        IsLight = light;
        Color panel = light ? LightPanel : DarkPanel;

        // Blurred: Windows' acrylic is the background. Transparent rather than none, so the
        // mouse still finds the panel.
        Panel = background switch
        {
            PanelBackground.Blurred => Brushes.Transparent,
            PanelBackground.Solid => Frozen(panel),
            _ => Frozen(Color.FromArgb(SeeThroughAlpha, panel.R, panel.G, panel.B)),
        };
        Text = light ? LightText : DarkText;
        HoveredTile = light ? LightHoveredTile : DarkHoveredTile;
        SelectedTile = light ? LightSelectedTile : DarkSelectedTile;
        Slot = light ? LightSlot : DarkSlot;

        // The accent shades WinUI uses on dark and on light backgrounds (new in .NET 9).
        Selection = Frozen(light ? SystemColors.AccentColorDark1 : SystemColors.AccentColorLight2);
    }

    public PanelBackground Background { get; }

    public bool IsLight { get; }

    public bool IsBlurred => Background == PanelBackground.Blurred;

    /// <summary>Behind the tiles.</summary>
    public Brush Panel { get; }

    /// <summary>The titles, and the line that a monitor has no windows.</summary>
    public Brush Text { get; }

    public Brush HoveredTile { get; }

    public Brush SelectedTile { get; }

    /// <summary>Under each thumbnail.</summary>
    public Brush Slot { get; }

    /// <summary>The selected tile's border: the accent colour.</summary>
    public Brush Selection { get; }

    /// <summary>Behind a tile's X with the mouse on it.</summary>
    public Brush CloseHovered => CloseRed;

    /// <summary>A tile's X with the mouse on it; elsewhere it has <see cref="Text"/>'s colour.</summary>
    public Brush CloseHoveredText => CloseOnRed;

    /// <summary>The look these settings give now.</summary>
    public static PanelLook For(Settings settings)
    {
        return new PanelLook(settings.Background, IsLightFor(settings.Colours));
    }

    /// <summary>Whether these colours are light now; also the tray menu's.</summary>
    public static bool IsLightFor(PanelColours colours)
    {
        return colours switch
        {
            PanelColours.Light => true,
            PanelColours.Dark => false,
            _ => WindowsIsLight(),
        };
    }

    // Dark when the value can't be read: the look OmniTab had before it read the mode.
    private static bool WindowsIsLight()
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(PersonalizeKey);
            return key?.GetValue(LightValue) is int value && value != 0;
        }
        catch (Exception e) when (e is SecurityException or IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static SolidColorBrush Frozen(Color color)
    {
        SolidColorBrush brush = new(color);
        brush.Freeze();
        return brush;
    }
}
