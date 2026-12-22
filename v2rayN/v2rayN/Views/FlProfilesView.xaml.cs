using System.ComponentModel;
using System.Diagnostics;
using System.Windows.Media;
using System.Windows.Media.Animation;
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

    public FlProfilesView()
    {
        InitializeComponent();
        DataContext = this;
        IsVisibleChanged += (_, _) => { if (!IsVisible && _sheetOpen) CloseNodeSheetInstant(); };
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape && _sheetOpen) { CloseNodeSheet(); e.Handled = true; } };
    }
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
        if (IsInsideButton(e.OriginalSource as DependencyObject)) return;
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

    // ── Shared-element detail bottom sheet ─────────────────────────────────
    private const double SheetWidth = 600;
    private const double SheetBottomGap = 16;
    private bool _sheetOpen, _sheetReady, _sheetDragging, _sheetClosing, _sheetSnapAnimating;
    private double _sheetFullHeight, _sheetHalfHeight, _sheetCollapsedHeight, _sheetCurrentHeight;
    private double _dragStartY, _dragStartHeight;
    private int _sheetToken;
    private readonly Stopwatch _dragClock = new();
    private readonly List<(double TimeMs, double Y)> _dragSamples = new();

    private static bool IsInsideButton(DependencyObject? node)
    {
        while (node != null)
        {
            if (node is Button) return true;
            node = node is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(node) : LogicalTreeHelper.GetParent(node);
        }
        return false;
    }

    private Border? FindCard(DependencyObject? node)
    {
        while (node != null && !ReferenceEquals(node, profilesRoot))
        {
            if (node is Border border && Math.Abs(border.Width - 308) < 0.1 && border.CornerRadius.TopLeft >= 20) return border;
            node = VisualTreeHelper.GetParent(node);
        }
        return null;
    }

    private void CardDetail_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement fe || fe.DataContext is not ProfileItemModel item) return;
        var card = FindCard(fe);
        if (card != null) OpenNodeSheet(item, card);
        e.Handled = true;
    }

    private void OpenNodeSheet(ProfileItemModel item, Border card)
    {
        if (_sheetOpen) return;
        var rootW = profilesRoot.ActualWidth;
        var rootH = profilesRoot.ActualHeight;
        if (rootW < 120 || rootH < 160) return;
        _sheetOpen = true;
        _sheetClosing = false;
        _sheetReady = false;
        _sheetDragging = false;
        _sheetSnapAnimating = false;
        var token = ++_sheetToken;

        _sheetFullHeight = Math.Min(592, Math.Max(340, rootH - 32));
        _sheetHalfHeight = Math.Round(_sheetFullHeight * 0.635);
        _sheetCollapsedHeight = Math.Round(_sheetFullHeight * 0.235);
        _sheetCurrentHeight = _sheetFullHeight;

        nodeDetailSheet.DataContext = item;
        nodeDetailSheet.Width = SheetWidth;
        nodeDetailSheet.Height = _sheetFullHeight;
        nodeDetailSheet.CornerRadius = new CornerRadius(28);
        nodeSheetBackdrop.BeginAnimation(OpacityProperty, null);
        nodeSheetBackdrop.Opacity = 0;
        nodeSheetContent.BeginAnimation(OpacityProperty, null);
        nodeSheetContent.Opacity = 0;

        var source = card.TransformToAncestor(profilesRoot).TransformBounds(new Rect(0, 0, card.ActualWidth, card.ActualHeight));
        var targetTop = rootH - SheetBottomGap - _sheetFullHeight;
        var targetCenterX = rootW / 2.0;
        var targetCenterY = targetTop + _sheetFullHeight / 2.0;
        var startScaleX = source.Width / SheetWidth;
        var startScaleY = source.Height / _sheetFullHeight;
        var startX = source.Left + source.Width / 2.0 - targetCenterX;
        var startY = source.Top + source.Height / 2.0 - targetCenterY;

        ClearTransformAnimation(nodeSheetScale, ScaleTransform.ScaleXProperty, startScaleX);
        ClearTransformAnimation(nodeSheetScale, ScaleTransform.ScaleYProperty, startScaleY);
        ClearTransformAnimation(nodeSheetTranslate, TranslateTransform.XProperty, startX);
        ClearTransformAnimation(nodeSheetTranslate, TranslateTransform.YProperty, startY);
        nodeSheetOverlay.Visibility = Visibility.Visible;

        // One continuous container grows from the source card rectangle to the detail sheet.
        // Its content fades in only after the surface has opened, so old and new text never overlap.
        var fluid = new ExponentialEase { Exponent = 5.0, EasingMode = EasingMode.EaseOut };
        var morphDuration = TimeSpan.FromMilliseconds(480);
        var scaleX = new DoubleAnimation(startScaleX, 1, morphDuration) { EasingFunction = fluid };
        scaleX.Completed += (_, _) =>
        {
            if (token != _sheetToken || !_sheetOpen) return;
            ClearTransformAnimation(nodeSheetScale, ScaleTransform.ScaleXProperty, 1);
            ClearTransformAnimation(nodeSheetScale, ScaleTransform.ScaleYProperty, 1);
            ClearTransformAnimation(nodeSheetTranslate, TranslateTransform.XProperty, 0);
            ClearTransformAnimation(nodeSheetTranslate, TranslateTransform.YProperty, 0);
            nodeDetailSheet.BeginAnimation(OpacityProperty, null);
            nodeDetailSheet.Opacity = 1;
            nodeDetailSheet.BeginAnimation(Border.CornerRadiusProperty, null);
            nodeDetailSheet.CornerRadius = new CornerRadius(28);
            nodeSheetContent.BeginAnimation(OpacityProperty, null);
            nodeSheetContent.Opacity = 1;
            nodeSheetBackdrop.BeginAnimation(OpacityProperty, null);
            nodeSheetBackdrop.Opacity = 1;
            profilesContentScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            profilesContentScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            profilesContentScale.ScaleX = 0.975;
            profilesContentScale.ScaleY = 0.975;
            _sheetReady = true;
        };
        nodeSheetScale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleX);
        nodeSheetScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(startScaleY, 1, morphDuration) { EasingFunction = fluid });
        nodeSheetTranslate.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(startX, 0, morphDuration) { EasingFunction = fluid });
        nodeSheetTranslate.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(startY, 0, morphDuration) { EasingFunction = fluid });
        nodeDetailSheet.BeginAnimation(Border.CornerRadiusProperty, new CornerRadiusAnimation { From = new CornerRadius(22), To = new CornerRadius(28), Duration = morphDuration, EasingFunction = fluid });
        nodeSheetBackdrop.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(260)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } });
        profilesContentScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1, 0.975, TimeSpan.FromMilliseconds(480)) { EasingFunction = fluid });
        profilesContentScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1, 0.975, TimeSpan.FromMilliseconds(480)) { EasingFunction = fluid });
        nodeSheetContent.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(250))
        {
            BeginTime = TimeSpan.FromMilliseconds(205), EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        });
    }

    private static void ClearTransformAnimation(Animatable target, DependencyProperty property, double value)
    {
        target.BeginAnimation(property, null);
        target.SetValue(property, value);
    }

    private void CloseNodeSheet_Click(object sender, RoutedEventArgs e) => CloseNodeSheet();

    private void NodeSheetBackdrop_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (_sheetOpen && _sheetReady) CloseNodeSheet();
    }

    private void CloseNodeSheet()
    {
        if (!_sheetOpen || _sheetClosing) return;
        _sheetDragging = false;
        _sheetReady = false;
        _sheetClosing = true;
        AnimateSheetTo(0, true);
    }

    private void CloseNodeSheetInstant()
    {
        _sheetToken++;
        _sheetOpen = _sheetReady = _sheetDragging = _sheetClosing = _sheetSnapAnimating = false;
        nodeDetailSheet.BeginAnimation(HeightProperty, null);
        nodeDetailSheet.BeginAnimation(OpacityProperty, null);
        nodeDetailSheet.BeginAnimation(Border.CornerRadiusProperty, null);
        nodeDetailSheet.CornerRadius = new CornerRadius(28);
        nodeSheetContent.BeginAnimation(OpacityProperty, null);
        nodeSheetBackdrop.BeginAnimation(OpacityProperty, null);
        profilesContentScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        profilesContentScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        profilesContentScale.ScaleX = profilesContentScale.ScaleY = 1;
        ClearTransformAnimation(nodeSheetScale, ScaleTransform.ScaleXProperty, 1);
        ClearTransformAnimation(nodeSheetScale, ScaleTransform.ScaleYProperty, 1);
        ClearTransformAnimation(nodeSheetTranslate, TranslateTransform.XProperty, 0);
        ClearTransformAnimation(nodeSheetTranslate, TranslateTransform.YProperty, 0);
        nodeSheetOverlay.Visibility = Visibility.Collapsed;
    }

    private void NodeSheet_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (!_sheetOpen || !_sheetReady || _sheetClosing) return;
        if (_sheetSnapAnimating)
        {
            var activeHeight = nodeDetailSheet.ActualHeight;
            nodeDetailSheet.BeginAnimation(HeightProperty, null);
            nodeDetailSheet.Height = activeHeight;
            _sheetCurrentHeight = activeHeight;
            _sheetSnapAnimating = false;
        }
        _sheetDragging = true;
        _sheetReady = true;
        _dragStartY = e.GetPosition(profilesRoot).Y;
        _dragStartHeight = _sheetCurrentHeight;
        _dragSamples.Clear();
        _dragSamples.Add((0, _dragStartY));
        _dragClock.Restart();
        nodeSheetDragArea.CaptureMouse();
        e.Handled = true;
    }

    private void NodeSheet_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_sheetDragging) return;
        var p = e.GetPosition(profilesRoot);
        var dy = p.Y - _dragStartY;
        var raw = _dragStartHeight - dy;
        var height = RubberBandSheetHeight(raw);
        _sheetCurrentHeight = height;
        SetSheetHeightImmediate(height);
        var ms = _dragClock.Elapsed.TotalMilliseconds;
        _dragSamples.Add((ms, p.Y));
        while (_dragSamples.Count > 2 && ms - _dragSamples[0].TimeMs > 120) _dragSamples.RemoveAt(0);
        e.Handled = true;
    }

    private void NodeSheet_MouseUp(object sender, MouseButtonEventArgs e)
    {
        if (!_sheetDragging) return;
        _sheetDragging = false;
        var p = e.GetPosition(profilesRoot);
        var now = _dragClock.Elapsed.TotalMilliseconds;
        _dragSamples.Add((now, p.Y));
        var velocityY = 0.0;
        var first = _dragSamples[0];
        var dt = (now - first.TimeMs) / 1000.0;
        if (dt > 0.004) velocityY = (p.Y - first.Y) / dt;
        _dragClock.Stop();
        if (nodeSheetDragArea.IsMouseCaptured) nodeSheetDragArea.ReleaseMouseCapture();
        SnapSheetByVelocity(-velocityY);
        e.Handled = true;
    }

    private void NodeSheet_LostMouseCapture(object sender, MouseEventArgs e)
    {
        if (!_sheetDragging) return;
        _sheetDragging = false;
        _dragClock.Stop();
        SnapSheetByVelocity(0);
    }

    private double RubberBandSheetHeight(double raw)
    {
        if (raw > _sheetFullHeight)
        {
            var over = raw - _sheetFullHeight;
            return _sheetFullHeight + 32.0 * over / (over + 32.0);
        }
        if (raw < _sheetCollapsedHeight)
        {
            if (raw <= 0) return 0;
            // Compressed rubber band below the smallest detent.
            return _sheetCollapsedHeight * Math.Pow(raw / _sheetCollapsedHeight, 0.55);
        }
        return raw;
    }

    private double BackdropOpacityFor(double height)
    {
        if (height <= 0) return 0;
        if (height >= _sheetCollapsedHeight)
            return 0.56 + 0.44 * Math.Clamp((height - _sheetCollapsedHeight) / Math.Max(1, _sheetFullHeight - _sheetCollapsedHeight), 0, 1);
        return 0.56 * height / _sheetCollapsedHeight;
    }

    private void SetSheetHeightImmediate(double height)
    {
        nodeDetailSheet.BeginAnimation(HeightProperty, null);
        nodeDetailSheet.Height = Math.Max(0, height);
        var fade = BackdropOpacityFor(height);
        nodeSheetBackdrop.BeginAnimation(OpacityProperty, null);
        nodeSheetBackdrop.Opacity = fade;
        var scale = 1.0 - 0.025 * Math.Clamp(height / _sheetFullHeight, 0, 1.05);
        profilesContentScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        profilesContentScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        profilesContentScale.ScaleX = profilesContentScale.ScaleY = scale;
        nodeSheetContent.BeginAnimation(OpacityProperty, null);
        nodeSheetContent.Opacity = Math.Clamp(height / Math.Max(1, _sheetCollapsedHeight * 0.9), 0, 1);
    }

    private void SnapSheetByVelocity(double heightVelocity)
    {
        _sheetReady = false;
        var current = _sheetCurrentHeight;
        var projected = current + heightVelocity * 0.17;
        if (projected < _sheetCollapsedHeight * 0.55 || (heightVelocity < -1450 && current < _sheetCollapsedHeight * 1.15))
        {
            _sheetClosing = true;
            AnimateSheetTo(0, true);
            return;
        }
        var anchors = new[] { _sheetCollapsedHeight, _sheetHalfHeight, _sheetFullHeight };
        var target = anchors.OrderBy(a => Math.Abs(a - projected)).First();
        // A decisive flick biases toward the next detent even from close to the current one.
        if (heightVelocity > 900 && target < _sheetFullHeight)
            target = anchors.FirstOrDefault(a => a > current + 1, _sheetFullHeight);
        else if (heightVelocity < -900 && target > _sheetCollapsedHeight)
            target = anchors.LastOrDefault(a => a < current - 1, _sheetCollapsedHeight);
        AnimateSheetTo(target, false);
    }

    private void AnimateSheetTo(double target, bool dismiss)
    {
        var token = ++_sheetToken;
        var start = _sheetCurrentHeight;
        var distance = Math.Abs(target - start);
        var duration = dismiss ? 235 : Math.Clamp(230 + distance / 1600.0 * 1000.0 / 2.2, 240, 420);
        var ease = dismiss ? (IEasingFunction)new CubicEase { EasingMode = EasingMode.EaseIn } : new BackEase { Amplitude = 0.07, EasingMode = EasingMode.EaseOut };
        var anim = new DoubleAnimation(start, target, TimeSpan.FromMilliseconds(duration)) { EasingFunction = ease };
        nodeSheetBackdrop.BeginAnimation(OpacityProperty, new DoubleAnimation(BackdropOpacityFor(target), TimeSpan.FromMilliseconds(Math.Min(duration, 330))) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } });
        if (!dismiss)
        {
            profilesContentScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1 - 0.025 * Math.Clamp(target / _sheetFullHeight, 0, 1.05), TimeSpan.FromMilliseconds(360)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } });
            profilesContentScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1 - 0.025 * Math.Clamp(target / _sheetFullHeight, 0, 1.05), TimeSpan.FromMilliseconds(360)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } });
            _sheetSnapAnimating = true;
        }
        anim.Completed += (_, _) =>
        {
            if (token != _sheetToken) return;
            if (dismiss)
            {
                CloseNodeSheetInstant();
                return;
            }
            nodeDetailSheet.BeginAnimation(HeightProperty, null);
            nodeDetailSheet.Height = target;
            _sheetCurrentHeight = target;
            _sheetSnapAnimating = false;
            var finalBackdrop = BackdropOpacityFor(target);
            nodeSheetBackdrop.BeginAnimation(OpacityProperty, null);
            nodeSheetBackdrop.Opacity = finalBackdrop;
            var scale = 1 - 0.025 * Math.Clamp(target / _sheetFullHeight, 0, 1.05);
            profilesContentScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            profilesContentScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            profilesContentScale.ScaleX = profilesContentScale.ScaleY = scale;
            nodeSheetContent.BeginAnimation(OpacityProperty, null);
            nodeSheetContent.Opacity = 1;
            _sheetReady = true;
        };
        nodeDetailSheet.BeginAnimation(HeightProperty, anim);
    }
}