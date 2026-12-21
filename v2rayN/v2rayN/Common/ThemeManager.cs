using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace v2rayN.Common;

internal enum AppThemeVariant
{
    Dark,
    Light
}

/// <summary>
/// Applies the dark/light palette used by Orin's modern Fl views.
/// FollowSystem listens to Windows personalisation changes; explicit Dark/Light choices are honoured too.
/// </summary>
internal static class ThemeManager
{
    private static bool _registered;
    private static bool _initialized;
    private static DispatcherTimer? _timer;

    public static AppThemeVariant Current { get; private set; } = AppThemeVariant.Dark;
    public static bool IsDark => Current == AppThemeVariant.Dark;

    public static event EventHandler? ThemeChanged;

    private static readonly IReadOnlyDictionary<string, string> DarkPalette = new Dictionary<string, string>
    {
        ["FlBg"] = "#FF0D0F11",
        ["FlSidebar"] = "#FF111315",
        ["FlCard"] = "#FF181B1F",
        ["FlCardHover"] = "#FF22262C",
        ["FlCardSoft"] = "#FF14171A",
        ["FlBorder"] = "#FF2C323A",
        ["FlBorderSoft"] = "#FF242930",
        ["FlAccent"] = "#FFFF6A2A",
        ["FlAccentHover"] = "#FFFF7F48",
        ["FlAccentPressed"] = "#FFE95A1D",
        ["FlAccentDim"] = "#FF35231A",
        ["FlText"] = "#FFF4F5F7",
        ["FlSubText"] = "#FFA7AEBA",
        ["FlMuted"] = "#FF77808D",
        ["FlGreen"] = "#FF45D69A",
        ["FlGold"] = "#FFFFC46B",
        ["FlBlue"] = "#FF70AFFF",
        ["FlRed"] = "#FFF07870",
        ["FlInput"] = "#FF121519",
        ["FlButtonHoverBg"] = "#FF2A3038",
        ["FlButtonHoverBorder"] = "#FF424B57",
        ["FlSelectHoverBorder"] = "#FF424A56",
        ["FlHoverBorderStrong"] = "#FF4A515C",
        ["FlControlHoverBorder"] = "#FF454C57",
        ["FlSwitchTrackOff"] = "#FF2D333B",
        ["FlSwitchThumbOff"] = "#FF8D96A3",
        ["FlMenuHover"] = "#FF2B3038",
        ["FlPopup"] = "#FF1A1D21",
        ["FlPopupBorder"] = "#FF353B44",
        ["FlAccentFocus"] = "#66FF6A2A",
        ["FlUpdateButton"] = "#FF1FB978",
        ["FlTopButton"] = "#FF24282E",
        ["FlNavSelected"] = "#FF20252B",
        ["FlNavHover"] = "#FF1B1F24",
        ["FlSidebarBorder"] = "#FF1E2226",
        ["FlChromeText"] = "#FF626B78",
        ["FlHeroBorder"] = "#FF3A2C26",
        ["FlBadgeBg"] = "#FF262B31",
        ["FlPillBg"] = "#FF13161A",
        ["FlPowerHalo"] = "#1AFF6A2A",
        ["FlPowerRing"] = "#33FF7A3D",
        ["FlActiveCard"] = "#FF241E1A",
        ["FlProtocolBadgeBg"] = "#FF272C33",
        ["FlWebBg"] = "#FF0D1117",
        ["FlTooltipBorder"] = "#FF3A404A",
        ["FlToastBg"] = "#FF1F2329",
        ["FlToastBorder"] = "#FF3A404A",
        ["FlRunningBadgeBg"] = "#FF2D4A3C",
        ["FlStoppedText"] = "#FF8B939F",
        ["FlStoppedBadgeBg"] = "#FF25292F"
    };

    private static readonly IReadOnlyDictionary<string, string> LightPalette = new Dictionary<string, string>
    {
        ["FlBg"] = "#FFF2F5F9",
        ["FlSidebar"] = "#FFFBFCFE",
        ["FlCard"] = "#FFFFFFFF",
        ["FlCardHover"] = "#FFF2F5FA",
        ["FlCardSoft"] = "#FFF7F9FC",
        ["FlBorder"] = "#FFD5DEE9",
        ["FlBorderSoft"] = "#FFE3E9F1",
        ["FlAccent"] = "#FFD94D16",
        ["FlAccentHover"] = "#FFE85D25",
        ["FlAccentPressed"] = "#FFC0410D",
        ["FlAccentDim"] = "#FFFFEEE2",
        ["FlText"] = "#FF182230",
        ["FlSubText"] = "#FF4F6073",
        ["FlMuted"] = "#FF64748B",
        ["FlGreen"] = "#FF12805C",
        ["FlGold"] = "#FFB5740A",
        ["FlBlue"] = "#FF256FC7",
        ["FlRed"] = "#FFCF4B4B",
        ["FlInput"] = "#FFF7F9FC",
        ["FlButtonHoverBg"] = "#FFEAF0F6",
        ["FlButtonHoverBorder"] = "#FFB8C6D6",
        ["FlSelectHoverBorder"] = "#FF9CAEC1",
        ["FlHoverBorderStrong"] = "#FFA9B9CB",
        ["FlControlHoverBorder"] = "#FF93A6BB",
        ["FlSwitchTrackOff"] = "#FFCDD7E2",
        ["FlSwitchThumbOff"] = "#FFFFFFFF",
        ["FlMenuHover"] = "#FFE8EEF5",
        ["FlPopup"] = "#FFFFFFFF",
        ["FlPopupBorder"] = "#FFCBD6E3",
        ["FlAccentFocus"] = "#80D94D16",
        ["FlUpdateButton"] = "#FF16A36F",
        ["FlTopButton"] = "#FFE8EEF5",
        ["FlNavSelected"] = "#FFFFEEE2",
        ["FlNavHover"] = "#FFF0F4F8",
        ["FlSidebarBorder"] = "#FFDFE7F0",
        ["FlChromeText"] = "#FF758396",
        ["FlHeroBorder"] = "#FFF2D6C2",
        ["FlBadgeBg"] = "#FFEFF3F7",
        ["FlPillBg"] = "#FFF1F4F8",
        ["FlPowerHalo"] = "#24FF6A2A",
        ["FlPowerRing"] = "#40FF7A3D",
        ["FlActiveCard"] = "#FFFFF4EA",
        ["FlProtocolBadgeBg"] = "#FFEDF2F7",
        ["FlWebBg"] = "#FFFFFFFF",
        ["FlTooltipBorder"] = "#FFCBD6E3",
        ["FlToastBg"] = "#FFFFFFFF",
        ["FlToastBorder"] = "#FFCBD6E3",
        ["FlRunningBadgeBg"] = "#FFE3F5ED",
        ["FlStoppedText"] = "#FF64748B",
        ["FlStoppedBadgeBg"] = "#FFEDF1F5"
    };

    private static readonly IReadOnlyDictionary<string, string> DarkColors = new Dictionary<string, string>
    {
        ["FlHeroStartColor"] = "#FF241C19",
        ["FlHeroEndColor"] = "#FF17191D"
    };

    private static readonly IReadOnlyDictionary<string, string> LightColors = new Dictionary<string, string>
    {
        ["FlHeroStartColor"] = "#FFFFF7F0",
        ["FlHeroEndColor"] = "#FFFFFFFF"
    };

    public static void Initialize()
    {
        if (!_registered)
        {
            _registered = true;
            SystemEvents.UserPreferenceChanged += OnSystemPreferenceChanged;
        }
        if (_timer == null && Application.Current != null)
        {
            // Some Windows builds do not broadcast a managed SystemEvents notification for theme changes.
            // A one-second registry poll is negligible and guarantees live dark/light following.
            _timer = new DispatcherTimer(DispatcherPriority.Background, Application.Current.Dispatcher)
            {
                Interval = TimeSpan.FromSeconds(1)
            };
            _timer.Tick += (_, _) => RefreshIfFollowingSystem();
            _timer.Start();
        }
        ApplyFromConfig(force: true);
    }

    private static void RefreshIfFollowingSystem()
    {
        string? mode = null;
        try { mode = AppManager.Instance.Config?.UiItem?.CurrentTheme; } catch { }
        if (mode is nameof(ETheme.Dark) or nameof(ETheme.Light)) return;
        Apply(IsSystemDark() ? AppThemeVariant.Dark : AppThemeVariant.Light);
    }

    public static void ApplyFromConfig(bool force = false)
    {
        string? mode = null;
        try { mode = AppManager.Instance.Config?.UiItem?.CurrentTheme; } catch { }
        var desired = mode switch
        {
            nameof(ETheme.Dark) => AppThemeVariant.Dark,
            nameof(ETheme.Light) => AppThemeVariant.Light,
            _ => IsSystemDark() ? AppThemeVariant.Dark : AppThemeVariant.Light
        };
        Apply(desired, force);
    }

    private static void OnSystemPreferenceChanged(object? sender, UserPreferenceChangedEventArgs e)
    {
        // Theme broadcasts arrive under different categories across Windows builds; any change rechecks the registry value.
        var app = Application.Current;
        if (app == null) return;
        _ = app.Dispatcher.BeginInvoke(new Action(RefreshIfFollowingSystem));
    }

    private static bool IsSystemDark()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is int value && value == 0;
        }
        catch
        {
            return false;
        }
    }

    private static void Apply(AppThemeVariant variant, bool force = false)
    {
        if (!force && _initialized && variant == Current) return;
        var app = Application.Current;
        if (app == null) return;
        Current = variant;
        _initialized = true;

        var palette = variant == AppThemeVariant.Dark ? DarkPalette : LightPalette;
        foreach (var pair in palette)
        {
            var color = (Color)ColorConverter.ConvertFromString(pair.Value)!;
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            app.Resources[pair.Key] = brush;
        }
        var colors = variant == AppThemeVariant.Dark ? DarkColors : LightColors;
        foreach (var pair in colors)
        {
            app.Resources[pair.Key] = (Color)ColorConverter.ConvertFromString(pair.Value)!;
        }
        ThemeChanged?.Invoke(null, EventArgs.Empty);
    }
}
