using System.Windows;
using System.Windows.Controls;
using ServiceLib.ViewModels;

namespace v2rayN.Views;

public partial class FlSettingsView : UserControl
{
    private MainWindowViewModel? _main;
    public event Action? BackupRequested;
    public event Action? UpdateRequested;
    public FlSettingsView() { InitializeComponent(); }
    public void Bind(MainWindowViewModel main) { _main = main; }
    private void Run(Action a) { try { a(); } catch (Exception ex) { Logging.SaveLog("FlSettingsView", ex); } }
    private void Cmd_Click(object sender, RoutedEventArgs e)
    {
        if (_main == null || sender is not Button { Tag: string tag }) return;
        Run(() => (tag switch
        {
            "OptionSetting" => _main.OptionSettingCmd, "RoutingSetting" => _main.RoutingSettingCmd, "DNSSetting" => _main.DNSSettingCmd,
            "FullConfigTemplate" => _main.FullConfigTemplateCmd, "GlobalHotkeySetting" => _main.GlobalHotkeySettingCmd, "Reload" => _main.ReloadCmd,
            "SubSetting" => _main.SubSettingCmd, "SubUpdate" => _main.SubUpdateCmd, "SubUpdateViaProxy" => _main.SubUpdateViaProxyCmd,
            "SubGroupUpdate" => _main.SubGroupUpdateCmd, "SubGroupUpdateViaProxy" => _main.SubGroupUpdateViaProxyCmd,
            "AddVmess" => _main.AddVmessServerCmd, "AddVless" => _main.AddVlessServerCmd, "AddHysteria2" => _main.AddHysteria2ServerCmd,
            "AddTrojan" => _main.AddTrojanServerCmd, "AddShadowsocks" => _main.AddShadowsocksServerCmd, "AddTuic" => _main.AddTuicServerCmd,
            "AddWireguard" => _main.AddWireguardServerCmd, "AddAnytls" => _main.AddAnytlsServerCmd, "AddNaive" => _main.AddNaiveServerCmd,
            "AddMasque" => _main.AddMasqueServerCmd, "AddSocks" => _main.AddSocksServerCmd, "AddHttp" => _main.AddHttpServerCmd,
            "AddCustom" => _main.AddCustomServerCmd, "AddCustomOutbound" => _main.AddCustomOutboundServerCmd, "AddPolicyGroup" => _main.AddPolicyGroupServerCmd,
            "AddProxyChain" => _main.AddProxyChainServerCmd, "Clipboard" => _main.AddServerViaClipboardCmd, "Scan" => _main.AddServerViaScanCmd, "Image" => _main.AddServerViaImageCmd,
            "OpenTheFileLocation" => _main.OpenTheFileLocationCmd, "ClearServerStatistics" => _main.ClearServerStatisticsCmd, "RebootAsAdmin" => _main.RebootAsAdminCmd,
            _ => null
        })?.Execute().Subscribe());
    }
    private void Backup_Click(object sender, RoutedEventArgs e) => BackupRequested?.Invoke();
    private void Update_Click(object sender, RoutedEventArgs e) => UpdateRequested?.Invoke();
}