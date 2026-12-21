using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ServiceLib.Enums;
using ServiceLib.Models.Dto;
using ServiceLib.ViewModels;

namespace v2rayN.Views;

public partial class FlProfilesView : UserControl, INotifyPropertyChanged
{
    private ProfilesViewModel? _profiles;
    public MainWindowViewModel? Main { get; private set; }
    public ProfilesViewModel? Profiles => _profiles;
    public event PropertyChangedEventHandler? PropertyChanged;
    public event Action? AdvancedRequested;

    public FlProfilesView() { InitializeComponent(); DataContext = this; }
    public void Bind(ProfilesViewModel profiles, MainWindowViewModel main)
    {
        _profiles = profiles; Main = main;
        DataContext = null; DataContext = this;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Profiles)));
    }
    private ProfileItemModel? Pick(object sender)
    {
        var item = (sender as FrameworkElement)?.DataContext as ProfileItemModel;
        if (item == null || _profiles == null) return null;
        _profiles.SelectedProfile = item;
        _profiles.SelectedProfiles = new List<ProfileItemModel> { item };
        return item;
    }
    private async void Card_Click(object sender, MouseButtonEventArgs e)
    {
        if (Pick(sender) != null) await _profiles!.SetDefaultServer();
    }
    private async void CtxSetDefault_Click(object sender, RoutedEventArgs e) { if (Pick(sender) != null) await _profiles!.SetDefaultServer(); }
    private async void CtxEdit_Click(object sender, RoutedEventArgs e) { if (Pick(sender) != null) await _profiles!.EditServerAsync(); }
    private void CtxCopy_Click(object sender, RoutedEventArgs e) { if (Pick(sender) != null) _profiles!.CopyServerCmd.Execute().Subscribe(); }
    private async void CtxShare_Click(object sender, RoutedEventArgs e) { if (Pick(sender) != null) await _profiles!.ShareServerAsync(); }
    private void CtxExport_Click(object sender, RoutedEventArgs e) { if (Pick(sender) != null) _profiles!.Export2ClientConfigCmd.Execute().Subscribe(); }
    private async void CtxTop_Click(object sender, RoutedEventArgs e) { if (Pick(sender) != null) await _profiles!.MoveServer(EMove.Top); }
    private async void CtxUp_Click(object sender, RoutedEventArgs e) { if (Pick(sender) != null) await _profiles!.MoveServer(EMove.Up); }
    private async void CtxDown_Click(object sender, RoutedEventArgs e) { if (Pick(sender) != null) await _profiles!.MoveServer(EMove.Down); }
    private async void CtxBottom_Click(object sender, RoutedEventArgs e) { if (Pick(sender) != null) await _profiles!.MoveServer(EMove.Bottom); }
    private async void CtxDelete_Click(object sender, RoutedEventArgs e) { if (Pick(sender) != null) await _profiles!.RemoveServerAsync(); }

    private async void Refresh_Click(object sender, RoutedEventArgs e) { if (_profiles != null) await _profiles.RefreshServers(); }
    private async void RealPing_Click(object sender, RoutedEventArgs e) { if (_profiles != null) await _profiles.ServerSpeedtest(ESpeedActionType.FastRealping); }
    private async void Mixed_Click(object sender, RoutedEventArgs e) { if (_profiles != null) await _profiles.ServerSpeedtest(ESpeedActionType.Mixedtest); }
    private async void Speed_Click(object sender, RoutedEventArgs e) { if (_profiles == null) return; if (_profiles.SelectedProfiles is not { Count: > 0 }) { var active = _profiles.ProfileItems.FirstOrDefault(p => p.IsActive); if (active == null) return; _profiles.SelectedProfiles = new List<ProfileItemModel> { active }; } await _profiles.ServerSpeedtest(ESpeedActionType.Speedtest); }
    private void Stop_Click(object sender, RoutedEventArgs e) { _profiles?.ServerSpeedtestStop(); }
    private async void UpdateSub_Click(object sender, RoutedEventArgs e) { if (Main != null) await Main.UpdateSubscriptionProcess("", true); }
    private void AddSub_Click(object sender, RoutedEventArgs e) { _profiles?.AddSubCmd.Execute().Subscribe(); }
    private void EditSub_Click(object sender, RoutedEventArgs e) { _profiles?.EditSubCmd.Execute().Subscribe(); }
    private async void Search_KeyDown(object sender, KeyEventArgs e) { if (e.Key == Key.Enter && _profiles != null) await _profiles.RefreshServers(); }
    private void Advanced_Click(object sender, RoutedEventArgs e) => AdvancedRequested?.Invoke();
}