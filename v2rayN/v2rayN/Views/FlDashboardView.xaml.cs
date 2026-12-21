using System.ComponentModel;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using ServiceLib.Enums;
using ServiceLib.ViewModels;

namespace v2rayN.Views;

public partial class FlDashboardView : UserControl, INotifyPropertyChanged
{
    private StatusBarViewModel? _status;
    private ProfilesViewModel? _profiles;
    private bool _coreRunning = true;
    private bool _coreBusy;
    private bool _restoreProxyAfterStart;
    public MainWindowViewModel? Main { get; private set; }
    public event PropertyChangedEventHandler? PropertyChanged;
    public event Action? OpenProfilesRequested;
    public event Action? OpenSettingsRequested;

    public FlDashboardView()
    {
        InitializeComponent();
        DataContext = this;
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
        }
        _status = status;
        _profiles = profiles;
        Main = main;
        _status.PropertyChanged += OnModelChanged;
        _profiles.PropertyChanged += OnModelChanged;
        _profiles.ProfileItems.CollectionChanged += OnCollectionChanged;
        DataContext = null;
        DataContext = this;
        RaiseAll();
    }

    private void OnCollectionChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e) => RaiseAll();
    private void OnModelChanged(object? sender, PropertyChangedEventArgs e) => RaiseAll();
    private void RaiseAll()
    {
        foreach (var name in new[] { nameof(ServiceStateText), nameof(NodeType), nameof(NodeName), nameof(NodeSubline), nameof(UploadText), nameof(DownloadText), nameof(SystemProxyText), nameof(IsSystemProxyOn), nameof(TunText), nameof(RoutingName), nameof(RoutingFullName), nameof(SubscriptionName), nameof(NodeCountText), nameof(PreviewNodes), nameof(IsCoreRunning), nameof(StateBrush), nameof(StateBadgeBrush), nameof(PowerOpacity), nameof(PowerTooltip) })
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    public bool IsCoreRunning => _coreRunning;
    public string ServiceStateText => _coreBusy ? "处理中…" : (_coreRunning ? "运行中" : "已停止");
    public Brush StateBrush => _coreRunning ? new SolidColorBrush(Color.FromRgb(0x45, 0xD6, 0x9A)) : new SolidColorBrush(Color.FromRgb(0x8B, 0x93, 0x9F));
    public Brush StateBadgeBrush => _coreRunning ? new SolidColorBrush(Color.FromRgb(0x2D, 0x4A, 0x3C)) : new SolidColorBrush(Color.FromRgb(0x25, 0x29, 0x2F));
    public double PowerOpacity => _coreRunning ? 1.0 : 0.48;
    public string PowerTooltip => _coreRunning ? "点击停止 v2rayN 内核" : "点击启动 v2rayN 内核";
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
        }
    }

    private void RoutingSelector_Click(object sender, RoutedEventArgs e)
    {
        routingPopup.IsOpen = !routingPopup.IsOpen;
    }

    private void RoutingList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (routingPopup.IsOpen && routingList.SelectedItem != null)
        {
            routingPopup.IsOpen = false;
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