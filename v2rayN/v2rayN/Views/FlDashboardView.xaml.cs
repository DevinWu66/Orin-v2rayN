using System.ComponentModel;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ServiceLib.Enums;
using ServiceLib.ViewModels;

namespace v2rayN.Views;

public partial class FlDashboardView : UserControl, INotifyPropertyChanged
{
    private StatusBarViewModel? _status;
    private ProfilesViewModel? _profiles;
    private bool _coreRunning = true;
    private bool _coreBusy;

    private CancellationTokenSource? _ipRefreshCts;
    private DispatcherTimer? _ipTimer;
    private DispatcherTimer? _ipDebounce;
    private IpLookupSnapshot? _ipSnapshot;
    private ImageSource? _flagSource;
    private bool _ipLoading;
    private string? _ipError;
    private string _observedRunning = string.Empty;
    private DateTime _lastIpSuccessUtc = DateTime.MinValue;
    private readonly Dictionary<string, ImageSource?> _flagCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<ProfileItemModel> _observedProfileItems = new();

    public MainWindowViewModel? Main { get; private set; }
    public event PropertyChangedEventHandler? PropertyChanged;
    public event Action? OpenProfilesRequested;
    public event Action? OpenSettingsRequested;

    public FlDashboardView()
    {
        InitializeComponent();
        DataContext = this;
        ThemeManager.ThemeChanged += OnThemeChanged;
        Loaded += (_, _) => EnsureIpTimer();
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible && _status != null && !_ipLoading && DateTime.UtcNow - _lastIpSuccessUtc > TimeSpan.FromSeconds(8))
            {
                _ = RefreshIpInfoAsync();
            }
        };
    }

    public StatusBarViewModel? Status => _status;
    public ProfilesViewModel? Profiles => _profiles;

    public void Bind(StatusBarViewModel status, ProfilesViewModel profiles, MainWindowViewModel main)
    {
        if (_status != null) _status.PropertyChanged -= OnModelChanged;
        if (_profiles != null)
        {
            _profiles.PropertyChanged -= OnModelChanged;
            _profiles.ProfileItems.CollectionChanged -= OnCollectionChanged;
            DetachProfileItemSubscriptions();
        }
        _status = status;
        _profiles = profiles;
        Main = main;
        _status.PropertyChanged += OnModelChanged;
        _profiles.PropertyChanged += OnModelChanged;
        _profiles.ProfileItems.CollectionChanged += OnCollectionChanged;
        AttachProfileItemSubscriptions();
        _observedRunning = _status.RunningServerDisplay ?? string.Empty;
        _firstRefreshDone = false;
        DataContext = null;
        DataContext = this;
        RaiseAll();
        EnsureIpTimer();
        _ = RefreshIpInfoAsync();
    }

    private void OnCollectionChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
    {
        AttachProfileItemSubscriptions();
        RaiseAll();
    }
    private void AttachProfileItemSubscriptions()
    {
        DetachProfileItemSubscriptions();
        if (_profiles == null) return;
        foreach (var item in _profiles.ProfileItems)
        {
            item.PropertyChanged += OnProfileItemChanged;
            _observedProfileItems.Add(item);
        }
    }

    private void DetachProfileItemSubscriptions()
    {
        foreach (var item in _observedProfileItems) item.PropertyChanged -= OnProfileItemChanged;
        _observedProfileItems.Clear();
    }

    private void OnProfileItemChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is not ProfileItemModel item || !item.IsActive) return;
        if (e.PropertyName is nameof(ProfileItemModel.Delay) or nameof(ProfileItemModel.DelayVal))
            RaiseAll();
    }

    private void OnModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (ReferenceEquals(sender, _status) && e.PropertyName == nameof(StatusBarViewModel.RunningServerDisplay))
        {
            var running = _status?.RunningServerDisplay ?? string.Empty;
            if (!string.Equals(running, _observedRunning, StringComparison.Ordinal))
            {
                _observedRunning = running;
                ScheduleIpRefresh(700);
            }
        }
        RaiseAll();
    }

    private void RaiseAll()
    {
        foreach (var name in new[] { nameof(ServiceStateText), nameof(NodeType), nameof(NodeName), nameof(NodeSubline), nameof(UploadText), nameof(DownloadText), nameof(SystemProxyText), nameof(IsSystemProxyOn), nameof(TunText), nameof(RoutingName), nameof(RoutingFullName), nameof(SubscriptionName), nameof(NodeCountText), nameof(PreviewNodes), nameof(IsCoreRunning), nameof(StateBrush), nameof(StateBadgeBrush), nameof(PowerOpacity), nameof(PowerTooltip), nameof(PowerRunningVisibility), nameof(PowerStoppedVisibility) })
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        NotifyIpChanged();
    }

    public bool IsCoreRunning => _coreRunning;
    public string ServiceStateText => _coreBusy ? "处理中…" : (_coreRunning ? "运行中" : "已停止");
    public Brush StateBrush => ThemeBrush(_coreRunning ? "FlGreen" : "FlStoppedText");
    public Brush StateBadgeBrush => ThemeBrush(_coreRunning ? "FlRunningBadgeBg" : "FlStoppedBadgeBg");
    public double PowerOpacity => 1.0;
    public string PowerTooltip => _coreRunning ? "点击停止 v2rayN 内核" : "点击启动 v2rayN 内核";
    public Visibility PowerRunningVisibility => Visibility.Visible;
    public Visibility PowerStoppedVisibility => Visibility.Collapsed;
    public string NodeType
    {
        get
        {
            var raw = _status?.RunningServerDisplay ?? string.Empty;
            var m = Regex.Match(raw, @"^\[([^\]]+)\]");
            return m.Success ? m.Groups[1].Value : "v2rayN";
        }
    }
    public string NodeName
    {
        get
        {
            var raw = _status?.RunningServerDisplay ?? "正在读取当前节点…";
            var m = Regex.Match(raw, @"^\[[^\]]+\]\s*(.+?)\s*\([^()]*\)\s*$");
            return m.Success ? m.Groups[1].Value : raw;
        }
    }
    public string NodeSubline
    {
        get
        {
            if (!_coreRunning) return "内核已停止 · 点击电源按钮启动";
            // The profile card and dashboard share the same live DelayVal of the running node.
            var active = _profiles?.ProfileItems.FirstOrDefault(item => item.IsActive);
            if (active != null && !string.IsNullOrWhiteSpace(active.DelayVal)) return $"当前延迟: {active.DelayVal} ms";
            var info = _status?.RunningInfoDisplay;
            if (!string.IsNullOrWhiteSpace(info)) return info!;
            var raw = _status?.RunningServerDisplay ?? string.Empty;
            var m = Regex.Match(raw, @"\(([^()]*)\)\s*$");
            return m.Success ? m.Groups[1].Value : "核心与订阅均由 v2rayN ServiceLib 管理";
        }
    }
    private static string SpeedPart(string? raw, bool download)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "0 B/s";
        var parts = raw!.Split('|');
        var s = download ? (parts.Length > 1 ? parts[1] : "0 B/s") : parts[0];
        var idx = s.LastIndexOf(':');
        if (idx >= 0) s = s[(idx + 1)..];
        s = s.Replace("↑", "").Replace("↓", "").Trim();
        return string.IsNullOrEmpty(s) ? "0 B/s" : s;
    }
    public string UploadText => SpeedPart(_status?.SpeedProxyDisplay, false);
    public string DownloadText => SpeedPart(_status?.SpeedProxyDisplay, true);
    public bool IsSystemProxyOn => _status?.SystemProxySelected == 1;
    public string SystemProxyText => _status?.SystemProxySelected switch { 1 => "已开启", 0 => "已关闭", 3 => "PAC 模式", _ => "未更改" };
    public string TunText => _status?.EnableTun == true ? "已开启" : "已关闭";
    public string RoutingName { get { var r = _status?.SelectedRouting?.Remarks ?? "规则"; var i = r.IndexOf('('); return i > 0 ? r[..i] : r; } }
    public string RoutingFullName => _status?.SelectedRouting?.Remarks ?? "规则";
    public string SubscriptionName => _profiles?.SelectedSub?.Remarks ?? _profiles?.SubItems.FirstOrDefault()?.Remarks ?? "飞鸟云";
    public string NodeCountText => $"{_profiles?.ProfileItems.Count ?? 0} 个节点";
    public IEnumerable<ProfileItemModel> PreviewNodes => (_profiles?.ProfileItems ?? Enumerable.Empty<ProfileItemModel>()).Where(p => !(p.Remarks ?? string.Empty).Contains("剩余流量") && !(p.Remarks ?? string.Empty).Contains("套餐到期")).OrderByDescending(p => p.IsActive).Take(3).ToList();

    // ── IP location and purity score (data and wording from ip.net.coffee) ──
    private bool _firstRefreshDone;

    public ImageSource? FlagSource => _flagSource;
    public Visibility FlagVisibility => _flagSource != null ? Visibility.Visible : Visibility.Collapsed;
    public Visibility ScoreStarVisibility => _ipSnapshot?.TrustScore.HasValue == true ? Visibility.Visible : Visibility.Collapsed;

    public string IpLocationText
    {
        get
        {
            if (_ipSnapshot != null) return _ipSnapshot.LocationText;
            if (_ipError != null && !_ipLoading) return "暂未获取";
            return "查询中…";
        }
    }

    public string IpScoreCombined
    {
        get
        {
            if (_ipSnapshot != null) return _ipSnapshot.TrustScore.HasValue ? _ipSnapshot.ScoreText + _ipSnapshot.TierText : "暂无评分";
            if (_ipError != null && !_ipLoading) return "暂未获取";
            return "查询中…";
        }
    }

    public Brush IpScoreBrush
    {
        get
        {
            var score = _ipSnapshot?.TrustScore;
            if (!score.HasValue) return ThemeBrush("FlSubText");
            if (score.Value >= 80) return ThemeBrush("FlGreen");
            if (score.Value >= 50) return ThemeBrush("FlBlue");
            if (score.Value >= 25) return ThemeBrush("FlGold");
            return ThemeBrush("FlRed");
        }
    }

    public string IpLocationTooltip
    {
        get
        {
            if (_ipSnapshot != null)
            {
                var tip = _ipSnapshot.IpAddress + " · " + _ipSnapshot.LocationText;
                return _ipError == null ? tip : tip + "（自动刷新暂未成功，当前显示上次结果）";
            }
            return _ipError ?? "正在从 ip.net.coffee 查询当前出口的位置";
        }
    }

    public string IpScoreTooltip
    {
        get
        {
            if (_ipSnapshot?.TrustScore is { } score)
            {
                var tip = $"ip.net.coffee 信任评分：{_ipSnapshot.ScoreText}（{_ipSnapshot.TierText}）";
                return _ipError == null ? tip : tip + " · 自动刷新暂未成功，当前显示上次结果";
            }
            return _ipError ?? "正在从 ip.net.coffee 查询 IP 评分";
        }
    }

    private void NotifyIpChanged()
    {
        foreach (var name in new[] { nameof(FlagSource), nameof(FlagVisibility), nameof(ScoreStarVisibility), nameof(IpLocationText), nameof(IpScoreCombined), nameof(IpScoreBrush), nameof(IpLocationTooltip), nameof(IpScoreTooltip) })
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    private static Brush ThemeBrush(string key)
    {
        return Application.Current?.TryFindResource(key) as Brush ?? Brushes.Transparent;
    }

    private void OnThemeChanged(object? sender, EventArgs e)
    {
        if (Dispatcher.CheckAccess()) RaiseAll();
        else _ = Dispatcher.BeginInvoke(new Action(RaiseAll));
    }

    private void EnsureIpTimer()
    {
        if (_ipTimer != null) return;
        _ipTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(45) };
        _ipTimer.Tick += async (_, _) =>
        {
            if (_status != null && IsVisible && !_ipLoading) await RefreshIpInfoAsync();
        };
        _ipTimer.Start();
    }

    /// <summary>Called when the dashboard becomes the visible page again.</summary>
    public void OnActivated()
    {
        if (_status == null || !_firstRefreshDone || _ipLoading) return;
        if (DateTime.UtcNow - _lastIpSuccessUtc > TimeSpan.FromSeconds(8)) _ = RefreshIpInfoAsync();
    }

    private void ScheduleIpRefresh(int delayMs)
    {
        _ipDebounce?.Stop();
        _ipDebounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(delayMs) };
        _ipDebounce.Tick += (_, _) =>
        {
            _ipDebounce?.Stop();
            _ipDebounce = null;
            if (_status != null && IsVisible) _ = RefreshIpInfoAsync();
        };
        _ipDebounce.Start();
    }

    private async Task RefreshIpInfoAsync()
    {
        if (_status == null) return;
        _ipRefreshCts?.Cancel();
        var cts = new CancellationTokenSource();
        _ipRefreshCts = cts;
        var ct = cts.Token;
        if (_ipSnapshot == null)
        {
            _ipLoading = true;
            _ipError = null;
            NotifyIpChanged();
        }

        try
        {
            var port = 0;
            try { port = AppManager.Instance.GetLocalPort(EInboundProtocol.socks); } catch (Exception ex) { Logging.SaveLog("FlDashboardView.IPPort", ex); }
            IpLookupSnapshot? snapshot = null;
            Exception? failure = null;
            var viaTunnel = _coreRunning && port > 0;

            if (viaTunnel)
            {
                // After a node switch the new core may need a brief moment before the mixed port accepts traffic.
                for (var attempt = 0; attempt < 3 && snapshot == null; attempt++)
                {
                    ct.ThrowIfCancellationRequested();
                    try { snapshot = await IpLookupService.LookupAsync(port, ct); }
                    catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
                    catch (Exception ex)
                    {
                        failure = ex;
                        if (attempt < 2) await Task.Delay(700, ct);
                    }
                }
            }
            else
            {
                try { snapshot = await IpLookupService.LookupAsync(null, ct); }
                catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
                catch (Exception ex) { failure = ex; }
            }

            ct.ThrowIfCancellationRequested();
            if (snapshot == null)
            {
                _ipError = failure?.GetBaseException().Message ?? "IP 信息查询失败";
                if (failure != null) Logging.SaveLog("FlDashboardView.IP", failure);
                return;
            }

            // Publish location and score as soon as the lookup answers; the flag is an optional enhancement.
            _ipSnapshot = snapshot;
            _flagSource = null;
            _ipError = null;
            _firstRefreshDone = true;
            _lastIpSuccessUtc = DateTime.UtcNow;
            NotifyIpChanged();

            if (!_flagCache.TryGetValue(snapshot.CountryCode, out var flag))
            {
                var flagBytes = await IpLookupService.GetFlagAsync(snapshot.CountryCode, snapshot.ProxyPort, ct);
                flag = flagBytes is { Length: > 0 } ? CreateBitmap(flagBytes) : null;
                _flagCache[snapshot.CountryCode] = flag;
            }
            ct.ThrowIfCancellationRequested();
            if (ReferenceEquals(_ipSnapshot, snapshot))
            {
                _flagSource = flag;
                NotifyIpChanged();
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return;
        }
        catch (Exception ex)
        {
            _ipError = ex.GetBaseException().Message;
            Logging.SaveLog("FlDashboardView.IP", ex);
        }
        finally
        {
            var isCurrent = ReferenceEquals(_ipRefreshCts, cts);
            if (isCurrent)
            {
                _ipRefreshCts = null;
                _ipLoading = false;
                NotifyIpChanged();
            }
            cts.Dispose();
            if (isCurrent && _ipError != null && _ipSnapshot == null && IsVisible)
            {
                ScheduleIpRefresh(8000);
            }
        }
    }

    private static ImageSource CreateBitmap(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes);
        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.StreamSource = stream;
        bitmap.EndInit();
        bitmap.Freeze();
        return bitmap;
    }

    private async void Power_Click(object sender, RoutedEventArgs e)
    {
        if (Main == null || _coreBusy) return;
        _coreBusy = true;
        RaiseAll();
        try
        {
            if (_coreRunning)
            {
                await CoreManager.Instance.CoreStop();
                AppManager.Instance.RunningCoreType = ECoreType.v2rayN;
                _coreRunning = false;
            }
            else
            {
                await Main.Reload();
                _coreRunning = true;
            }
        }
        catch (Exception ex)
        {
            Logging.SaveLog("FlDashboardView", ex);
        }
        finally
        {
            _coreBusy = false;
            RaiseAll();
            ScheduleIpRefresh(700);
        }
    }

    private bool _routingOpen;
    private int _routingMorphGeneration;

    private void RoutingSelector_Click(object sender, RoutedEventArgs e)
    {
        if (_routingOpen) CloseRoutingMorph();
        else OpenRoutingMorph();
    }

    private void OpenRoutingMorph()
    {
        if (_routingOpen) return;
        _routingOpen = true;
        _routingMorphGeneration++;
        double startWidth = Math.Max(140, routingSelector.ActualWidth);
        double startHeight = Math.Max(36, routingSelector.ActualHeight);
        double targetWidth = Math.Max(startWidth + 28, 368);
        double targetHeight = Math.Clamp(54 + Math.Max(1, routingList.Items.Count) * 38, 138, 318);
        var startRadius = new CornerRadius(18);
        var targetRadius = new CornerRadius(22);
        var fluid = new ExponentialEase { Exponent = 4, EasingMode = EasingMode.EaseOut };

        routingMorphPanel.BeginAnimation(FrameworkElement.WidthProperty, null);
        routingMorphPanel.BeginAnimation(FrameworkElement.HeightProperty, null);
        routingMorphPanel.BeginAnimation(Border.CornerRadiusProperty, null);
        routingMorphContent.BeginAnimation(OpacityProperty, null);
        routingMorphContent.Opacity = 0;
        routingMorphPanel.Width = startWidth;
        routingMorphPanel.Height = startHeight;
        routingMorphPanel.CornerRadius = startRadius;
        routingPopup.HorizontalOffset = 0;
        routingPopup.VerticalOffset = 0;
        routingPopup.IsOpen = true;

        var duration = TimeSpan.FromMilliseconds(390);
        routingMorphPanel.BeginAnimation(FrameworkElement.WidthProperty, new DoubleAnimation(startWidth, targetWidth, duration) { EasingFunction = fluid });
        routingMorphPanel.BeginAnimation(FrameworkElement.HeightProperty, new DoubleAnimation(startHeight, targetHeight, duration) { EasingFunction = fluid });
        routingMorphPanel.BeginAnimation(Border.CornerRadiusProperty, new CornerRadiusAnimation { From = startRadius, To = targetRadius, Duration = duration, EasingFunction = fluid });
        routingMorphContent.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(190))
        {
            BeginTime = TimeSpan.FromMilliseconds(155), EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        });
    }

    private void CloseRoutingMorph()
    {
        if (!_routingOpen) return;
        _routingOpen = false;
        var generation = ++_routingMorphGeneration;
        double currentWidth = routingMorphPanel.ActualWidth;
        double currentHeight = routingMorphPanel.ActualHeight;
        var currentRadius = routingMorphPanel.CornerRadius;
        double targetWidth = Math.Max(140, routingSelector.ActualWidth);
        double targetHeight = Math.Max(36, routingSelector.ActualHeight);
        var fluid = new ExponentialEase { Exponent = 3.2, EasingMode = EasingMode.EaseOut };
        var duration = TimeSpan.FromMilliseconds(245);
        routingMorphContent.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(110)));
        routingMorphPanel.BeginAnimation(FrameworkElement.HeightProperty, new DoubleAnimation(currentHeight, targetHeight, duration) { EasingFunction = fluid });
        routingMorphPanel.BeginAnimation(Border.CornerRadiusProperty, new CornerRadiusAnimation { From = currentRadius, To = new CornerRadius(18), Duration = duration, EasingFunction = fluid });
        var finish = new DoubleAnimation(currentWidth, targetWidth, duration) { EasingFunction = fluid };
        finish.Completed += (_, _) =>
        {
            if (generation == _routingMorphGeneration && !_routingOpen) routingPopup.IsOpen = false;
        };
        routingMorphPanel.BeginAnimation(FrameworkElement.WidthProperty, finish);
    }

    private void RoutingPopup_Closed(object? sender, EventArgs e)
    {
        _routingOpen = false;
        _routingMorphGeneration++;
        routingMorphPanel.BeginAnimation(FrameworkElement.WidthProperty, null);
        routingMorphPanel.BeginAnimation(FrameworkElement.HeightProperty, null);
        routingMorphPanel.BeginAnimation(Border.CornerRadiusProperty, null);
        routingMorphContent.BeginAnimation(OpacityProperty, null);
        routingMorphContent.Opacity = 0;
    }

    private void RoutingList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_routingOpen && routingPopup.IsOpen && routingList.SelectedItem != null)
        {
            CloseRoutingMorph();
        }
    }

    private bool _syncingTun;
    private void TunSwitch_Checked(object sender, RoutedEventArgs e)
    {
        if (_status == null || _syncingTun || _status.EnableTun) return;
        if (!Utils.IsAdministrator())
        {
            _syncingTun = true;
            tunSwitch.IsChecked = false;
            _syncingTun = false;
            AppEvents.SendSnackMsgRequested.Publish("TUN 模式需要管理员权限，请在设置中使用“以管理员身份重启”");
            return;
        }
        _status.EnableTun = true;
    }
    private void TunSwitch_Unchecked(object sender, RoutedEventArgs e)
    {
        if (_status == null || _syncingTun || !_status.EnableTun) return;
        _status.EnableTun = false;
    }
    private void ProxySwitch_Checked(object sender, RoutedEventArgs e)
    {
        if (_status == null || _status.SystemProxySelected == 1) return;
        _status.SystemProxySetCmd.Execute().Subscribe();
    }
    private void ProxySwitch_Unchecked(object sender, RoutedEventArgs e)
    {
        if (_status == null || _status.SystemProxySelected == 0) return;
        _status.SystemProxyClearCmd.Execute().Subscribe();
    }
    private async void RefreshSub_Click(object sender, RoutedEventArgs e) { if (Main != null) await Main.UpdateSubscriptionProcess("", true); }
    private async void Ping_Click(object sender, RoutedEventArgs e) { if (_profiles != null) await _profiles.ServerSpeedtest(ESpeedActionType.FastRealping); }
    private async void Speed_Click(object sender, RoutedEventArgs e) { if (_profiles == null) return; if (_profiles.SelectedProfiles is not { Count: > 0 }) { var active = _profiles.ProfileItems.FirstOrDefault(p => p.IsActive); if (active == null) return; _profiles.SelectedProfiles = new List<ProfileItemModel> { active }; } await _profiles.ServerSpeedtest(ESpeedActionType.Speedtest); }
    private void OpenProfiles_Click(object sender, RoutedEventArgs e) => OpenProfilesRequested?.Invoke();
    private void OpenSettings_Click(object sender, RoutedEventArgs e) => OpenSettingsRequested?.Invoke();
}
