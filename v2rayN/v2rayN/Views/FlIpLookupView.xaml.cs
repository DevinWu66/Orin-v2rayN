using System.Windows;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Core;

namespace v2rayN.Views;

public partial class FlIpLookupView : UserControl
{
    private const string HomeUrl = "https://ip.net.coffee/";
    private Task? _initTask;
    private bool _initialized;

    public FlIpLookupView()
    {
        InitializeComponent();
        ThemeManager.ThemeChanged += OnThemeChanged;
    }

    private void OnThemeChanged(object? sender, EventArgs e)
    {
        if (Browser.CoreWebView2 == null) return;
        if (Dispatcher.CheckAccess()) ApplyPreferredColorScheme();
        else _ = Dispatcher.BeginInvoke(new Action(ApplyPreferredColorScheme));
    }

    private static void ApplyPreferredColorScheme(CoreWebView2 core)
    {
        try
        {
            core.Profile.PreferredColorScheme = ThemeManager.IsDark
                ? CoreWebView2PreferredColorScheme.Dark
                : CoreWebView2PreferredColorScheme.Light;
        }
        catch
        {
            // Older WebView2 runtimes may not support preferred color scheme.
        }
    }

    private void ApplyPreferredColorScheme()
    {
        if (Browser.CoreWebView2 != null) ApplyPreferredColorScheme(Browser.CoreWebView2);
    }

    public Task ActivateAsync()
    {
        if (_initialized) return Task.CompletedTask;
        _initTask ??= InitializeBrowserAsync();
        return _initTask;
    }

    private async Task InitializeBrowserAsync()
    {
        try
        {
            var userDataFolder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Orin-v2rayN", "WebView2");
            Directory.CreateDirectory(userDataFolder);

            var options = new CoreWebView2EnvironmentOptions("--disable-features=msWebOOUI,msPdfOOUI");
            var environment = await CoreWebView2Environment.CreateAsync(null, userDataFolder, options);
            await Browser.EnsureCoreWebView2Async(environment);

            var core = Browser.CoreWebView2;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.AreDefaultContextMenusEnabled = true;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.IsZoomControlEnabled = false;
            core.Settings.IsBuiltInErrorPageEnabled = false;
            core.Settings.AreBrowserAcceleratorKeysEnabled = true;
            ApplyPreferredColorScheme(core);

            try
            {
                await core.AddScriptToExecuteOnDocumentCreatedAsync(IpPageEnhancer.DocumentScript);
            }
            catch (Exception ex)
            {
                // The lookup remains fully usable even if a future runtime declines script injection.
                Logging.SaveLog("FlIpLookupView.Enhance", ex);
            }

            core.NavigationStarting += (_, args) =>
            {
                if (!Uri.TryCreate(args.Uri, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
                {
                    args.Cancel = true;
                    return;
                }
            };
            core.NavigationCompleted += OnNavigationCompleted;
            core.NewWindowRequested += (_, args) =>
            {
                // Links from the embedded site stay in this view instead of launching another browser.
                args.Handled = true;
                if (Uri.TryCreate(args.Uri, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
                {
                    core.Navigate(uri.AbsoluteUri);
                }
            };

            _initialized = true;
            Dispatcher.Invoke(() =>
            {
                ShowLoading();
                core.Navigate(HomeUrl);
            });
        }
        catch (Exception ex)
        {
            _initTask = null;
            Logging.SaveLog("FlIpLookupView", ex);
            Dispatcher.Invoke(() => ShowError("浏览组件没有准备好，请确认 WebView2 运行时已安装后重试。", "初始化信息：" + ex.Message));
        }
    }

    private void OnNavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        Dispatcher.Invoke(() =>
        {
            if (e.IsSuccess)
            {
                stateHost.Visibility = Visibility.Collapsed;
                Browser.Visibility = Visibility.Visible;
                return;
            }
            var status = e.WebErrorStatus;
            if (status == CoreWebView2WebErrorStatus.OperationCanceled)
            {
                return;
            }
            ShowError("暂时连不上 ip.net.coffee，请检查网络或代理后再试。", "连接信息：" + status + "（" + e.HttpStatusCode + "）");
        });
    }

    private async void Retry_Click(object sender, RoutedEventArgs e)
    {
        if (!_initialized)
        {
            await ActivateAsync();
            return;
        }
        var core = Browser.CoreWebView2;
        if (core == null)
        {
            ShowError("浏览组件没有准备好，请稍后重试。", string.Empty);
            return;
        }
        ShowLoading();
        core.Navigate(HomeUrl + "?t=" + DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture));
    }

    private void ShowLoading()
    {
        Browser.Visibility = Visibility.Collapsed;
        stateHost.Visibility = Visibility.Visible;
        stateIconBadge.Visibility = Visibility.Visible;
        stateIcon.Kind = MaterialDesignThemes.Wpf.PackIconKind.Web;
        stateTitle.Text = "正在载入 IP 查询…";
        stateDetail.Text = "正在与 ip.net.coffee 建立安全连接";
        retryButton.Visibility = Visibility.Collapsed;
    }

    private void ShowError(string title, string detail)
    {
        Browser.Visibility = Visibility.Collapsed;
        stateHost.Visibility = Visibility.Visible;
        stateIconBadge.Visibility = Visibility.Visible;
        stateIcon.Kind = MaterialDesignThemes.Wpf.PackIconKind.Earth;
        stateTitle.Text = title;
        stateDetail.Text = detail;
        stateDetail.Visibility = string.IsNullOrWhiteSpace(detail) ? Visibility.Collapsed : Visibility.Visible;
        retryButton.Visibility = Visibility.Visible;
    }
}
