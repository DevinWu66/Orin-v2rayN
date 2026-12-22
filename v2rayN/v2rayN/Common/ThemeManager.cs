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
/// Orin Clear design tokens. The modern Fl views use the application-wide dynamic palette;
/// FollowSystem tracks Windows personalisation live and explicit Light/Dark choices still win.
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
        ["FlOnAccent"] = "#FFFFFFFF",
        ["FlAccentGlow"] = "#3D4F8FFF",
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
        ["FlBg"] = "#FFF3F7FC",
        ["FlSidebar"] = "#D9FFFFFF",
        ["FlCard"] = "#FFFCFFFF",
        ["FlCardHover"] = "#FFF1F6FD",
        ["FlCardSoft"] = "#FFF5F8FD",
        ["FlBorder"] = "#FFD5E0EE",
        ["FlBorderSoft"] = "#FFE3EBF5",
        ["FlAccent"] = "#FF1F63D6",
        ["FlAccentHover"] = "#FF3578EA",
        ["FlAccentPressed"] = "#FF174FB3",
        ["FlAccentDim"] = "#FFE5F0FF",
        ["FlOnAccent"] = "#FFFFFFFF",
        ["FlAccentGlow"] = "#241F63D6",
        ["FlText"] = "#FF152238",
        ["FlSubText"] = "#FF4E6079",
        ["FlMuted"] = "#FF6A7C93",
        ["FlGreen"] = "#FF0E9270",
        ["FlGold"] = "#FFB87A0A",
        ["FlBlue"] = "#FF1F6FD1",
        ["FlRed"] = "#FFD44B5A",
        ["FlInput"] = "#FFF5F8FD",
        ["FlButtonHoverBg"] = "#FFEAF1FB",
        ["FlButtonHoverBorder"] = "#FFBACCE3",
        ["FlSelectHoverBorder"] = "#FF9DB8DB",
        ["FlHoverBorderStrong"] = "#FFA1BCDE",
        ["FlControlHoverBorder"] = "#FF8EAACD",
        ["FlSwitchTrackOff"] = "#FFCBD8E8",
        ["FlSwitchThumbOff"] = "#FFFFFFFF",
        ["FlMenuHover"] = "#FFE8F1FC",
        ["FlPopup"] = "#FFFFFFFF",
        ["FlPopupBorder"] = "#FFD1DEEF",
        ["FlAccentFocus"] = "#991F63D6",
        ["FlUpdateButton"] = "#FF149C7B",
        ["FlTopButton"] = "#FFEAF1FA",
        ["FlNavSelected"] = "#FFE3EEFF",
        ["FlNavHover"] = "#FFF0F5FC",
        ["FlSidebarBorder"] = "#FFDCE6F3",
        ["FlChromeText"] = "#FF7689A1",
        ["FlHeroBorder"] = "#FFCFDDF1",
        ["FlBadgeBg"] = "#FFE8F0FB",
        ["FlPillBg"] = "#FFF0F5FC",
        ["FlPowerHalo"] = "#26FF6A2A",
        ["FlPowerRing"] = "#55FF7A3D",
        ["FlActiveCard"] = "#FFEAF3FF",
        ["FlProtocolBadgeBg"] = "#FFEAF1FA",
        ["FlWebBg"] = "#FFFFFFFF",
        ["FlTooltipBorder"] = "#FFD1DEEF",
        ["FlToastBg"] = "#FFFFFFFF",
        ["FlToastBorder"] = "#FFD1DEEF",
        ["FlRunningBadgeBg"] = "#FFDFF6EE",
        ["FlStoppedText"] = "#FF6B7E96",
        ["FlStoppedBadgeBg"] = "#FFEDF2F8"
    };

    private static readonly IReadOnlyDictionary<string, string> DarkColors = new Dictionary<string, string>
    {
        ["FlHeroStartColor"] = "#FF241C19",
        ["FlHeroMidColor"] = "#FF1E1B1B",
        ["FlHeroEndColor"] = "#FF17191D",
        ["FlBackdropStartColor"] = "#FF0D0F11",
        ["FlBackdropEndColor"] = "#FF121417"
    };

    private static readonly IReadOnlyDictionary<string, string> LightColors = new Dictionary<string, string>
    {
        ["FlHeroStartColor"] = "#FFE6F1FF",
        ["FlHeroMidColor"] = "#FFEFF6FF",
        ["FlHeroEndColor"] = "#FFFAFCFF",
        ["FlBackdropStartColor"] = "#FFF9FBFF",
        ["FlBackdropEndColor"] = "#FFE8F1FB"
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
