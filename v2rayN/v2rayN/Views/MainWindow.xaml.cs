using System.Diagnostics;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using MaterialDesignThemes.Wpf;
using v2rayN.Base;
using v2rayN.Manager;

namespace v2rayN.Views;

public partial class MainWindow
{
    // Ambient aurora runs at ~24 fps: it is low-frequency light, so 60 fps adds cost without visible benefit.
    private DispatcherTimer? _ambientTimer;
    private readonly Stopwatch _ambientClock = Stopwatch.StartNew();
    private double _ambientLastSeconds;
    private double _ambientT;

    private static Config _config;
    private readonly SingleReplaceableDisposable _layoutBindingsDisposable = new();
    private CheckUpdateView? _checkUpdateView;
    private BackupAndRestoreView? _backupAndRestoreView;
    private System.Windows.Forms.NotifyIcon? _winTray;

    public MainWindow()
    {
        InitializeComponent();
        try
        {
            var trayExe = Path.Combine(AppContext.BaseDirectory, "v2rayN.exe");
            if (File.Exists(trayExe))
            {
                trayIcon.Icon = System.Drawing.Icon.ExtractAssociatedIcon(trayExe);
            }
        }
        catch (Exception ex) { Logging.SaveLog("TrayIconInit", ex); }
        _config = AppManager.Instance.Config;
        ThreadPool.RegisterWaitForSingleObject(App.ProgramStarted, OnProgramStarted, null, -1, false);
        App.Current.SessionEnding += Current_SessionEnding;
        Closing += MainWindow_Closing;
        PreviewKeyDown += MainWindow_PreviewKeyDown;
        txtSideVersion.Text = Utils.GetVersion();
        dashboardView.OpenProfilesRequested += () => { if (navProfiles != null) navProfiles.IsChecked = true; };
        dashboardView.OpenSettingsRequested += () => { if (navSettings != null) navSettings.IsChecked = true; };
        profilesView.AdvancedRequested += ShowAdvancedProfiles;
        settingsView.BackupRequested += ShowBackupAndRestore;
        settingsView.UpdateRequested += ShowCheckUpdate;

        this.WhenActivated(disposables =>
        {
            this.WhenAnyValue(v => v.ViewModel.StatusBarViewModel)
                .Subscribe(vm =>
                {
                    ViewHost.Show(statusBarHost, vm);
                    dashboardView.Bind(vm, ViewModel.ProfilesViewModel, ViewModel);
                    vm.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(vm.RunningServerDisplay)) Dispatcher.Invoke(() => txtSideNode.Text = vm.RunningServerDisplay); if (e.PropertyName == nameof(vm.SystemProxySelected)) Dispatcher.BeginInvoke(new Action(async () => await RefreshTrayIconAsync())); };
                    txtSideNode.Text = vm.RunningServerDisplay;
                }).DisposeWith(disposables);
            this.WhenAnyValue(v => v.ViewModel.ProfilesViewModel)
                .Subscribe(vm =>
                {
                    ViewHost.Show(legacyProfilesHost, vm);
                    profilesView.Bind(vm, ViewModel);
                }).DisposeWith(disposables);
            this.WhenAnyValue(v => v.ViewModel).Where(vm => vm != null)
                .Subscribe(vm => settingsView.Bind(vm)).DisposeWith(disposables);

            ViewModel.ReadTextFromClipboardInteraction.RegisterHandler(interaction =>
            {
                var clipboardData = WindowsUtils.GetClipboardData();
                interaction.SetOutput(clipboardData);
            }).DisposeWith(disposables);
            ViewModel.ScanScreenInteraction.RegisterHandler(interaction =>
            {
                ShowHideWindow(false);
                if (Application.Current?.MainWindow is { } window)
                {
                    var bytes = QRCodeWindowsUtils.CaptureScreen(window);
                    interaction.SetOutput(bytes);
                }
                ShowHideWindow(true);
            }).DisposeWith(disposables);
            ViewModel.BrowseImageFileInteraction.RegisterHandler(interaction =>
            {
                if (UI.OpenFileDialog(out var fileName, "PNG|*.png|All|*.*") != true)
                {
                    interaction.SetOutput(null);
                    return;
                }
                interaction.SetOutput(fileName);
            }).DisposeWith(disposables);
            ViewModel.ShowHideWindowInteraction.RegisterHandler(interaction =>
            {
                ShowHideWindow(interaction.Input);
                interaction.SetOutput(RxVoid.Default);
            }).DisposeWith(disposables);

            AppEvents.SendSnackMsgRequested.AsObservable().ObserveOn(RxSchedulers.MainThreadScheduler)
                .Subscribe(async content => await DelegateSnackMsg(content)).DisposeWith(disposables);
            AppEvents.AppExitRequested.AsObservable().ObserveOn(RxSchedulers.MainThreadScheduler)
                .Subscribe(_ => StorageUI()).DisposeWith(disposables);
            AppEvents.ShutdownRequested.AsObservable().ObserveOn(RxSchedulers.MainThreadScheduler)
                .Subscribe(Shutdown).DisposeWith(disposables);
        });

        Title = $"Orin-v2rayN  {Utils.GetVersion()} - {(Utils.IsAdministrator() ? ResUI.RunAsAdmin : ResUI.NotRunAsAdmin)}";
        Activated += (_, _) => StartAmbientFlow();
        Deactivated += (_, _) => StopAmbientFlow();
        IsVisibleChanged += (_, _) => { if (IsVisible && IsActive) StartAmbientFlow(); else StopAmbientFlow(); };
        Closed += (_, _) => StopAmbientFlow();
        Loaded += (_, _) => { if (IsVisible && IsActive) StartAmbientFlow(); };
        if (_config.UiItem.AutoHideStartup) WindowState = WindowState.Minimized;
        // Orin uses WPF default hardware rendering for fluid motion on the modern UI.
        WindowsManager.Instance.RegisterGlobalHotkey(_config, OnHotkeyHandler, null);
    }

    private void StartAmbientFlow()
    {
        if (_ambientTimer != null) return;
        _ambientLastSeconds = _ambientClock.Elapsed.TotalSeconds;
        _ambientTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(42) };
        _ambientTimer.Tick += OnAmbientTick;
        _ambientTimer.Start();
    }

    private void StopAmbientFlow()
    {
        if (_ambientTimer == null) return;
        _ambientTimer.Stop();
        _ambientTimer.Tick -= OnAmbientTick;
        _ambientTimer = null;
    }

    private void OnAmbientTick(object? sender, EventArgs e)
    {
        if (!IsVisible || WindowState == WindowState.Minimized) return;
        var now = _ambientClock.Elapsed.TotalSeconds;
        var dt = Math.Clamp(now - _ambientLastSeconds, 0.0, 0.1);
        _ambientLastSeconds = now;
        _ambientT += dt;
        // Smooth opposing Lissajous paths sweep both glows across the whole window, including under the translucent sidebar.
        OrbATranslate.X = 1120.0 * (0.5 - 0.5 * Math.Cos(_ambientT * 2 * Math.PI / 16.0));
        OrbATranslate.Y = 620.0 * (0.5 - 0.5 * Math.Cos(_ambientT * 2 * Math.PI / 19.0));
        OrbBTranslate.X = -820.0 * (0.5 - 0.5 * Math.Cos(_ambientT * 2 * Math.PI / 14.0));
        OrbBTranslate.Y = -590.0 * (0.5 - 0.5 * Math.Cos(_ambientT * 2 * Math.PI / 17.0));
    }

    private sealed class TrayColorTable : System.Windows.Forms.ProfessionalColorTable
    {
        private static System.Drawing.Color Bg => ThemeManager.IsDark ? System.Drawing.Color.FromArgb(26, 29, 33) : System.Drawing.Color.White;
        private static System.Drawing.Color Hover => ThemeManager.IsDark ? System.Drawing.Color.FromArgb(43, 48, 56) : System.Drawing.Color.FromArgb(232, 241, 251);
        private static System.Drawing.Color Border => ThemeManager.IsDark ? System.Drawing.Color.FromArgb(58, 64, 74) : System.Drawing.Color.FromArgb(209, 222, 239);
        public override System.Drawing.Color MenuBorder => Border;
        public override System.Drawing.Color MenuItemBorder => ThemeManager.IsDark ? System.Drawing.Color.FromArgb(255, 138, 96) : System.Drawing.Color.FromArgb(31, 99, 214);
        public override System.Drawing.Color MenuItemSelected => Hover;
        public override System.Drawing.Color MenuItemSelectedGradientBegin => Hover;
        public override System.Drawing.Color MenuItemSelectedGradientEnd => Hover;
        public override System.Drawing.Color ToolStripDropDownBackground => Bg;
        public override System.Drawing.Color ImageMarginGradientBegin => Bg;
        public override System.Drawing.Color ImageMarginGradientMiddle => Bg;
        public override System.Drawing.Color ImageMarginGradientEnd => Bg;
        public override System.Drawing.Color SeparatorDark => Border;
        public override System.Drawing.Color SeparatorLight => Border;
    }

    private void InitWinFormsTray()
    {
        try
        {
            if (_winTray != null) return;
            var exe = Path.Combine(AppContext.BaseDirectory, "v2rayN.exe");
            var icon = System.Drawing.Icon.ExtractAssociatedIcon(exe);
            var menu = new System.Windows.Forms.ContextMenuStrip
            {
                Renderer = new System.Windows.Forms.ToolStripProfessionalRenderer(new TrayColorTable()),
                BackColor = ThemeManager.IsDark ? System.Drawing.Color.FromArgb(26, 29, 33) : System.Drawing.Color.White,
                ForeColor = ThemeManager.IsDark ? System.Drawing.Color.FromArgb(244, 245, 247) : System.Drawing.Color.FromArgb(21, 34, 56),
                ShowImageMargin = false,
                ShowCheckMargin = true,
                Font = new System.Drawing.Font("Microsoft YaHei UI", 9F),
                Padding = new System.Windows.Forms.Padding(6, 6, 6, 6)
            };
            menu.Opening += (_, _) => BuildTrayMenu(menu);
            _winTray = new System.Windows.Forms.NotifyIcon { Icon = icon, Text = "Orin-v2rayN", Visible = true, ContextMenuStrip = menu };
            _winTray.MouseClick += (_, e) => { if (e.Button == System.Windows.Forms.MouseButtons.Left) ShowHideWindow(null); };
            _winTray.MouseDoubleClick += (_, e) => { if (e.Button == System.Windows.Forms.MouseButtons.Left) ShowHideWindow(true); };
            _ = RefreshTrayIconAsync();
            Logging.SaveLog("TrayIconInit: WinForms tray created");
        }
        catch (Exception ex) { Logging.SaveLog("TrayIconInit", ex); }
    }

    private async Task RefreshTrayIconAsync()
    {
        try
        {
            if (_winTray == null) return;
            var icon = await WindowsManager.Instance.GetNotifyIcon(_config);
            _winTray.Icon = icon;
        }
        catch (Exception ex) { Logging.SaveLog("TrayIconRefresh", ex); }
    }

    private void BuildTrayMenu(System.Windows.Forms.ContextMenuStrip menu)
    {
        menu.Items.Clear();
        var dark = ThemeManager.IsDark;
        var bg = dark ? System.Drawing.Color.FromArgb(26, 29, 33) : System.Drawing.Color.White;
        menu.BackColor = bg;
        var fg = dark ? System.Drawing.Color.FromArgb(244, 245, 247) : System.Drawing.Color.FromArgb(21, 34, 56);
        menu.ForeColor = fg;
        var accent = dark ? System.Drawing.Color.FromArgb(255, 138, 96) : System.Drawing.Color.FromArgb(31, 99, 214);
        System.Windows.Forms.ToolStripMenuItem Make(string text, EventHandler? click = null, bool bold = false, bool danger = false, bool? check = null)
        {
            var it = new System.Windows.Forms.ToolStripMenuItem(text)
            {
                ForeColor = danger ? accent : fg,
                Padding = new System.Windows.Forms.Padding(8, 5, 18, 5),
                Font = new System.Drawing.Font("Microsoft YaHei UI", 9F, bold ? System.Drawing.FontStyle.Bold : System.Drawing.FontStyle.Regular)
            };
            if (check.HasValue) it.Checked = check.Value;
            if (click != null) it.Click += click;
            return it;
        }
        void StyleSub(System.Windows.Forms.ToolStripMenuItem parent)
        {
            parent.DropDown.Renderer = menu.Renderer;
            parent.DropDown.BackColor = bg;
            parent.DropDown.ForeColor = fg;
            parent.DropDown.Font = new System.Drawing.Font("Microsoft YaHei UI", 9F);
            parent.DropDown.Padding = new System.Windows.Forms.Padding(6, 6, 6, 6);
            if (parent.DropDown is System.Windows.Forms.ToolStripDropDownMenu dm) { dm.ShowImageMargin = false; dm.ShowCheckMargin = true; }
        }
        void Sep() => menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
        var status = ViewModel?.StatusBarViewModel;
        var profiles = ViewModel?.ProfilesViewModel;
        menu.Items.Add(Make("显示主窗口", (_, _) => ShowHideWindow(true), bold: true));
        Sep();
        var proxyMenu = Make("系统代理");
        if (status != null)
        {
            proxyMenu.DropDownItems.Add(Make("开启系统代理", (_, _) => status.SystemProxySetCmd.Execute().Subscribe(), check: status.SystemProxySelected == 1));
            proxyMenu.DropDownItems.Add(Make("清除系统代理", (_, _) => status.SystemProxyClearCmd.Execute().Subscribe(), check: status.SystemProxySelected == 0));
            proxyMenu.DropDownItems.Add(Make("不改变系统代理", (_, _) => status.SystemProxyNothingCmd.Execute().Subscribe(), check: status.SystemProxySelected == 2));
            if (status.BlSystemProxyPacVisible) proxyMenu.DropDownItems.Add(Make("PAC 模式", (_, _) => status.SystemProxyPacCmd.Execute().Subscribe(), check: status.SystemProxySelected == 3));
        }
        StyleSub(proxyMenu);
        menu.Items.Add(proxyMenu);
        var routingMenu = Make("路由模式");
        if (status != null)
        {
            foreach (var r in status.RoutingItems.ToList())
            {
                var item = r;
                routingMenu.DropDownItems.Add(Make(item.Remarks, (_, _) => status.SelectedRouting = item, check: ReferenceEquals(status.SelectedRouting, item) || status.SelectedRouting?.Id == item.Id));
            }
        }
        StyleSub(routingMenu);
        menu.Items.Add(routingMenu);
        if (status != null)
        {
            menu.Items.Add(Make("TUN 模式", (_, _) =>
            {
                if (!status.EnableTun && !Utils.IsAdministrator())
                {
                    _winTray?.ShowBalloonTip(2500, "v2rayN", "TUN 模式需要管理员权限", System.Windows.Forms.ToolTipIcon.Info);
                    return;
                }
                status.EnableTun = !status.EnableTun;
            }, check: status.EnableTun));
        }
        var nodesMenu = Make("切换节点");
        if (profiles != null)
        {
            foreach (var n in profiles.ProfileItems.Where(x => !(x.Remarks ?? string.Empty).Contains("剩余流量") && !(x.Remarks ?? string.Empty).Contains("套餐到期")).ToList())
            {
                var node = n;
                nodesMenu.DropDownItems.Add(Make(node.Remarks, async (_, _) =>
                {
                    profiles.SelectedProfile = node;
                    profiles.SelectedProfiles = new List<ProfileItemModel> { node };
                    await profiles.SetDefaultServer();
                }, check: node.IsActive));
            }
        }
        StyleSub(nodesMenu);
        menu.Items.Add(nodesMenu);
        Sep();
        menu.Items.Add(Make("重载配置 / 重启核心", async (_, _) => { if (ViewModel != null) await ViewModel.Reload(); }));
        menu.Items.Add(Make("经代理更新全部订阅", async (_, _) => { if (ViewModel != null) await ViewModel.UpdateSubscriptionProcess("", true); }));
        menu.Items.Add(Make("从剪贴板导入节点", async (_, _) => { if (ViewModel != null) await ViewModel.AddServerViaClipboardAsync(null); }));
        if (status != null) menu.Items.Add(Make("复制代理命令", (_, _) => status.CopyProxyCmdToClipboardCmd.Execute().Subscribe()));
        Sep();
        menu.Items.Add(Make("退出 v2rayN", async (_, _) => { _winTray?.Dispose(); await AppManager.Instance.AppExitAsync(true); }, danger: true));
    }

    private void OnProgramStarted(object state, bool timeout)
    {
        Application.Current?.Dispatcher.Invoke(() => ShowHideWindow(true));
    }

    private DispatcherTimer? _toastTimer;
    private async Task DelegateSnackMsg(string content)
    {
        if (string.IsNullOrWhiteSpace(content)) return;
        FlToastText.Text = content.Trim();
        FlToast.Visibility = Visibility.Visible;
        _toastTimer?.Stop();
        _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(6) };
        _toastTimer.Tick += (_, _) => { _toastTimer?.Stop(); FlToast.Visibility = Visibility.Collapsed; };
        _toastTimer.Start();
        await Task.CompletedTask;
    }

    private void OnHotkeyHandler(EGlobalHotkey e)
    {
        switch (e)
        {
            case EGlobalHotkey.ShowForm: ShowHideWindow(null); break;
            case EGlobalHotkey.SystemProxyClear:
            case EGlobalHotkey.SystemProxySet:
            case EGlobalHotkey.SystemProxyUnchanged:
            case EGlobalHotkey.SystemProxyPac:
                AppEvents.SysProxyChangeRequested.Publish((ESysProxyType)((int)e - 1)); break;
        }
    }

    private void MainWindow_Closing(object? sender, CancelEventArgs e)
    {
        e.Cancel = true;
        ShowHideWindow(false);
    }

    private async void Current_SessionEnding(object sender, SessionEndingCancelEventArgs e)
    {
        Logging.SaveLog("Current_SessionEnding");
        StorageUI();
        await AppManager.Instance.AppExitAsync(false);
    }

    private void Shutdown(bool obj) => Application.Current.Shutdown();

    private void MainWindow_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (Keyboard.IsKeyDown(Key.LeftCtrl) || Keyboard.IsKeyDown(Key.RightCtrl))
        {
            switch (e.Key)
            {
                case Key.V:
                    if (Keyboard.FocusedElement is TextBox) return;
                    AddServerViaClipboardAsync().ContinueWith(_ => { });
                    break;
                case Key.S:
                    ScanScreenTaskAsync().ContinueWith(_ => { });
                    break;
            }
        }
        else if (e.Key == Key.F5) ViewModel?.Reload();
    }

    public async Task AddServerViaClipboardAsync()
    {
        var clipboardData = WindowsUtils.GetClipboardData();
        if (clipboardData.IsNotEmpty() && ViewModel != null) await ViewModel.AddServerViaClipboardAsync(clipboardData);
    }

    private async Task ScanScreenTaskAsync()
    {
        ShowHideWindow(false);
        if (Application.Current?.MainWindow is Window window)
        {
            var bytes = QRCodeWindowsUtils.CaptureScreen(window);
            await ViewModel?.ScanScreenResult(bytes);
        }
        ShowHideWindow(true);
    }

    private void ShowCheckUpdate()
    {
        _checkUpdateView ??= new CheckUpdateView();
        _checkUpdateView.ViewModel = ViewModel?.CheckUpdateViewModel;
        DialogHost.Show(_checkUpdateView, "RootDialog");
        AppEvents.HasUpdateNotified.Publish(false);
    }

    private void ShowBackupAndRestore()
    {
        _backupAndRestoreView ??= new BackupAndRestoreView();
        _backupAndRestoreView.ViewModel = ViewModel?.BackupAndRestoreViewModel;
        DialogHost.Show(_backupAndRestoreView, "RootDialog");
    }

    private void TrayIcon_TrayLeftMouseUp(object sender, RoutedEventArgs e) => ShowHideWindow(null);
    private void TrayIcon_TrayMouseDoubleClick(object sender, RoutedEventArgs e) => ShowHideWindow(true);
    private void TrayShow_Click(object sender, RoutedEventArgs e) => ShowHideWindow(true);
    private void TrayProxyOn_Click(object sender, RoutedEventArgs e) { ViewModel?.StatusBarViewModel.SystemProxySetCmd.Execute().Subscribe(); }
    private void TrayProxyOff_Click(object sender, RoutedEventArgs e) { ViewModel?.StatusBarViewModel.SystemProxyClearCmd.Execute().Subscribe(); }
    private async void TrayExit_Click(object sender, RoutedEventArgs e) { try { trayIcon.Dispose(); } catch { } await AppManager.Instance.AppExitAsync(true); }
    private async void QuickReload_Click(object sender, RoutedEventArgs e) { if (ViewModel != null) await ViewModel.Reload(); }
    private void QuickCheckUpdate_Click(object sender, RoutedEventArgs e) => ShowCheckUpdate();
    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void Maximize_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        btnMaximize.Content = WindowState == WindowState.Maximized ? "❐" : "□";
    }
    private void Close_Click(object sender, RoutedEventArgs e) { StorageUI(); ShowHideWindow(false); }

    private void Nav_Checked(object sender, RoutedEventArgs e)
    {
        if (pageDashboard == null || pageIpLookup == null) return;
        if (sender == navDashboard) ShowPage(pageDashboard);
        else if (sender == navProfiles) ShowPage(pageProfiles);
        else if (sender == navSettings) ShowPage(pageSettings);
        else if (sender == navIpLookup) ShowPage(pageIpLookup);
    }

    private void ShowPage(Grid page)
    {
        if (page != pageAdvanced) MoveAdvancedBack();
        foreach (var p in new[] { pageDashboard, pageProfiles, pageSettings, pageIpLookup, pageAdvanced }) p.Visibility = Visibility.Collapsed;
        page.Visibility = Visibility.Visible;
        if (page == pageIpLookup)
        {
            _ = ipLookupView.ActivateAsync();
        }
        else if (page == pageDashboard)
        {
            dashboardView.OnActivated();
        }
    }

    private void ShowAdvancedProfiles()
    {
        if (advancedProfilesHost.Content == null && legacyProfilesHost.Content is UIElement view)
        {
            legacyProfilesHost.Content = null;
            advancedProfilesHost.Content = view;
        }
        ShowPage(pageAdvanced);
    }

    private void MoveAdvancedBack()
    {
        if (advancedProfilesHost.Content is UIElement view)
        {
            advancedProfilesHost.Content = null;
            legacyProfilesHost.Content = view;
        }
    }

    private void BackModern_Click(object sender, RoutedEventArgs e)
    {
        MoveAdvancedBack();
        if (navProfiles != null) navProfiles.IsChecked = true;
        ShowPage(pageProfiles);
    }

    public void ShowHideWindow(bool? blShow)
    {
        var bl = blShow ?? !AppManager.Instance.ShowInTaskbar;
        if (bl)
        {
            this.Show();
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            this.Activate();
            this.Focus();
        }
        else this.Hide();
        AppManager.Instance.ShowInTaskbar = bl;
    }

    protected override void OnLoaded(object? sender, RoutedEventArgs e)
    {
        base.OnLoaded(sender, e);
        var wa = SystemParameters.WorkArea;
        Width = Math.Min(1320, Math.Max(MinWidth, wa.Width - 48));
        Height = Math.Min(860, Math.Max(MinHeight, wa.Height - 48));
        Left = wa.Left + (wa.Width - Width) / 2; Top = wa.Top + (wa.Height - Height) / 2;
        InitWinFormsTray();
        if (_config.UiItem.AutoHideStartup) ShowHideWindow(false);
    }

    private void StorageUI()
    {
        ConfigHandler.SaveWindowSizeItem(_config, GetType().Name, Width, Height);
    }
}