using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using OmniTab.Core;
using static OmniTab.NativeMethods;

namespace OmniTab;

/// <summary>
/// The settings window, opened by the menu's "Settings...": the menu's settings and the two hotkeys, each with a
/// line saying what it does (To do 12). A change is used and saved at once, as a click in the
/// menu is, so there's no OK or Cancel; a change in the menu shows here too. Pause and Exit
/// are only in the menu. Dark or light as the Look's Colours say, as the menu is.
/// </summary>
internal sealed partial class SettingsWindow : Window
{
    // WPF's own Windows 11 (Fluent) style, in the desktop runtime since .NET 9. WPF's
    // ThemeMode would set it, but is still experimental in .NET 10 (warning WPF0001), so the
    // dictionaries go in the window's resources, as in the menu's probe (docs/research/tray-menu.md).
    private static readonly Uri DarkStyle = new("/PresentationFramework.Fluent;component/Themes/Fluent.Dark.xaml", UriKind.Relative);
    private static readonly Uri LightStyle = new("/PresentationFramework.Fluent;component/Themes/Fluent.Light.xaml", UriKind.Relative);

    private readonly Func<Settings> _settings;
    private readonly Action<Settings> _changeSettings;
    private readonly Func<bool> _startsWithWindows;
    private readonly Action<bool> _setStartWithWindows;

    // True while the controls are set from the settings, so their events change nothing.
    private bool _showing;

    // The colours in use; null until the first ShowSettings.
    private bool? _light;

    /// <param name="settings">The settings in use.</param>
    /// <param name="changeSettings">Uses and saves these settings.</param>
    /// <param name="startsWithWindows">Whether Windows starts this copy at sign-in, read from the registry.</param>
    /// <param name="setStartWithWindows">Turns Start with Windows on or off.</param>
    public SettingsWindow(
        Func<Settings> settings,
        Action<Settings> changeSettings,
        Func<bool> startsWithWindows,
        Action<bool> setStartWithWindows)
    {
        _settings = settings;
        _changeSettings = changeSettings;
        _startsWithWindows = startsWithWindows;
        _setStartWithWindows = setStartWithWindows;
        InitializeComponent();

        OnPickKey(AllWindowsKey, (settings, key) => settings.WithAllWindowsKey(key));
        OnPickKey(OwnWindowsKey, (settings, key) => settings.WithOwnWindowsKey(key));
        OnPick(EveryMonitor, s => s with { Monitors = MonitorMode.All });
        OnPick(ActiveMonitorOnly, s => s with { Monitors = MonitorMode.Active });
        OnPick(MouseMonitor, s => s with { ActiveMonitor = ActiveMonitorMode.Cursor });
        OnPick(FrontWindowMonitor, s => s with { ActiveMonitor = ActiveMonitorMode.Foreground });
        OnPick(BackgroundSeeThrough, s => s with { Background = PanelBackground.SeeThrough });
        OnPick(BackgroundBlurred, s => s with { Background = PanelBackground.Blurred });
        OnPick(BackgroundSolid, s => s with { Background = PanelBackground.Solid });
        OnPick(ColoursFollowWindows, s => s with { Colours = PanelColours.FollowWindows });
        OnPick(ColoursDark, s => s with { Colours = PanelColours.Dark });
        OnPick(ColoursLight, s => s with { Colours = PanelColours.Light });
        StartWithWindows.Checked += (_, _) => Change(() => _setStartWithWindows(true));
        StartWithWindows.Unchecked += (_, _) => Change(() => _setStartWithWindows(false));

        ShowSettings();

        // Task Manager may have turned Start with Windows off meanwhile.
        Activated += (_, _) => ShowSettings();
        SourceInitialized += (_, _) => ShowTitleBarColours();
    }

    /// <summary>
    /// Shows the settings as they are now, Start with Windows as the registry has it, and takes
    /// their colours. The active monitor's choices are greyed out while every monitor has a panel.
    /// </summary>
    public void ShowSettings()
    {
        Settings settings = _settings();
        bool activeOnly = settings.Monitors == MonitorMode.Active;
        _showing = true;
        try
        {
            AllWindowsKey.SelectedIndex = Hotkeys.Choices.ToList().IndexOf(settings.AllWindowsKey);
            OwnWindowsKey.SelectedIndex = Hotkeys.Choices.ToList().IndexOf(settings.OwnWindowsKey);
            EveryMonitor.IsChecked = !activeOnly;
            ActiveMonitorOnly.IsChecked = activeOnly;
            MouseMonitor.IsChecked = settings.ActiveMonitor == ActiveMonitorMode.Cursor;
            FrontWindowMonitor.IsChecked = settings.ActiveMonitor == ActiveMonitorMode.Foreground;
            MouseMonitor.IsEnabled = activeOnly;
            FrontWindowMonitor.IsEnabled = activeOnly;
            BackgroundSeeThrough.IsChecked = settings.Background == PanelBackground.SeeThrough;
            BackgroundBlurred.IsChecked = settings.Background == PanelBackground.Blurred;
            BackgroundSolid.IsChecked = settings.Background == PanelBackground.Solid;
            ColoursFollowWindows.IsChecked = settings.Colours == PanelColours.FollowWindows;
            ColoursDark.IsChecked = settings.Colours == PanelColours.Dark;
            ColoursLight.IsChecked = settings.Colours == PanelColours.Light;
            StartWithWindows.IsChecked = _startsWithWindows();
        }
        finally
        {
            _showing = false;
        }

        UseColours(PanelLook.IsLightFor(settings.Colours));
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Close();
        }
    }

    // A key picked in a hotkey's list: the other hotkey's key swaps with this one's (Settings).
    private void OnPickKey(ComboBox list, Func<Settings, Hotkey, Settings> change)
    {
        foreach (Hotkey key in Hotkeys.Choices)
        {
            list.Items.Add(Hotkeys.KeyName(key));
        }

        list.SelectionChanged += (_, _) =>
        {
            if (!_showing && list.SelectedIndex >= 0)
            {
                Change(() => _changeSettings(change(_settings(), Hotkeys.Choices[list.SelectedIndex])));
            }
        };
    }

    private void OnPick(RadioButton button, Func<Settings, Settings> change)
    {
        button.Checked += (_, _) => Change(() => _changeSettings(change(_settings())));
    }

    // A pick or a tick: changed, then every control shown again, also when the change failed,
    // so none stays as WPF set it at the click.
    private void Change(Action change)
    {
        if (_showing)
        {
            return;
        }

        try
        {
            change();
        }
        finally
        {
            ShowSettings();
        }
    }

    // The Fluent dictionaries' colours, which the window's DynamicResources follow at once.
    private void UseColours(bool light)
    {
        if (_light == light)
        {
            return;
        }

        _light = light;
        Resources.MergedDictionaries.Clear();
        Resources.MergedDictionaries.Add(new ResourceDictionary { Source = light ? LightStyle : DarkStyle });
        ShowTitleBarColours();
    }

    // Windows draws the title bar: light by default, dark when asked.
    private void ShowTitleBarColours()
    {
        nint hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == 0 || _light is not bool light)
        {
            return;
        }

        int dark = light ? 0 : 1;
        DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));
    }
}
