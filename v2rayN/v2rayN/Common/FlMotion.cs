using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace v2rayN.Common;

internal static class MotionRuntime
{
    private static readonly List<Action<double>> Subscribers = new();
    private static readonly Stopwatch Clock = Stopwatch.StartNew();
    private static TimeSpan _last;
    private static DispatcherTimer? _timer;

    public static void Subscribe(Action<double> tick)
    {
        if (!Subscribers.Contains(tick))
        {
            Subscribers.Add(tick);
            if (_timer == null)
            {
                _last = Clock.Elapsed;
                _timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(16) };
                _timer.Tick += OnTick;
                _timer.Start();
            }
        }
    }

    public static void Unsubscribe(Action<double> tick)
    {
        Subscribers.Remove(tick);
        if (Subscribers.Count == 0)
        {
            _timer?.Stop();
            _timer = null;
        }
    }

    private static void OnTick(object? sender, EventArgs e)
    {
        var now = Clock.Elapsed;
        var dt = (now - _last).TotalSeconds;
        _last = now;
        if (dt <= 0) return;
        dt = Math.Min(dt, 0.033);
        foreach (var tick in Subscribers.ToArray()) tick(dt);
    }
}

/// <summary>Attached pointer-reactive card materials: projective tilt and radial reflection sheen.</summary>
public static class FlCardMotion
{
    private static readonly ConditionalWeakTable<Border, CardMotionState> States = new();

    public static readonly DependencyProperty EnabledProperty = DependencyProperty.RegisterAttached(
        "Enabled", typeof(bool), typeof(FlCardMotion), new PropertyMetadata(false, OnEnabledChanged));

    public static void SetEnabled(DependencyObject element, bool value) => element.SetValue(EnabledProperty, value);
    public static bool GetEnabled(DependencyObject element) => (bool)element.GetValue(EnabledProperty);

    private static void OnEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not Border border) return;
        if ((bool)e.NewValue)
        {
            if (States.TryGetValue(border, out _)) return;
            var state = new CardMotionState(border);
            States.Add(border, state);
            state.Attach();
        }
        else if (States.TryGetValue(border, out var state))
        {
            state.Dispose();
            States.Remove(border);
        }
    }
}

internal sealed class CardMotionState : IDisposable
{
    private const double Stiffness = 180;
    private const double Damping = 23;
    private const double MaxTiltX = 2.8;
    private const double MaxTiltY = 3.6;

    private readonly Border _border;
    private readonly Action<double> _tick;
    private FlCardFxAdorner? _adorner;
    private bool _disposed;
    private double _rotX, _rotY, _velX, _velY, _targetX, _targetY;
    private bool _ticking;
    private TransformGroup? _tiltGroup;
    private SkewTransform? _tiltSkew;
    private ScaleTransform? _tiltScale;

    public CardMotionState(Border border)
    {
        _border = border;
        _tick = OnTick;
    }

    public void Attach()
    {
        _border.Loaded += OnLoaded;
        _border.Unloaded += OnUnloaded;
        _border.IsVisibleChanged += OnIsVisibleChanged;
        _border.MouseEnter += OnMouseEnter;
        _border.MouseMove += OnMouseMove;
        _border.MouseLeave += OnMouseLeave;
        _border.MouseLeftButtonUp += OnMouseUp;
        _border.SizeChanged += OnSizeChanged;
        if (_border.IsLoaded) OnLoaded(_border, new RoutedEventArgs());
    }

    private void OnLoaded(object? sender, RoutedEventArgs e)
    {
        if (_disposed) return;
        UpdateActivity();
    }

    private void OnUnloaded(object? sender, RoutedEventArgs e)
    {
        StopTilt();
    }

    private void OnIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        UpdateActivity();
    }

    private void UpdateActivity()
    {
        if (_disposed || !_border.IsLoaded) return;
        if (_border.IsVisible)
        {
            // Adorner is created lazily on first pointer entry; idle cards cost only layout.
        }
        else
        {
            _targetX = _targetY = 0;
            if (_adorner != null) _adorner.FadeSheenTo(0);
        }
    }

    private void EnsureAdorner()
    {
        if (_adorner != null) return;
        var layer = AdornerLayer.GetAdornerLayer(_border);
        if (layer == null)
        {
            _border.Dispatcher.BeginInvoke(new Action(() => { if (!_disposed && _border.IsVisible) EnsureAdorner(); }), DispatcherPriority.Loaded);
            return;
        }
        _adorner = new FlCardFxAdorner(_border);
        layer.Add(_adorner);
    }

    private void OnMouseEnter(object sender, MouseEventArgs e)
    {
        EnsureAdorner();
        _adorner?.SetPointer(e.GetPosition(_border));
        _adorner?.FadeSheenTo(0.82);
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        if (_disposed) return;
        var point = e.GetPosition(_border);
        var w = Math.Max(1, _border.ActualWidth);
        var h = Math.Max(1, _border.ActualHeight);
        var nx = Math.Clamp((point.X / w - 0.5) * 2.0, -1.0, 1.0);
        var ny = Math.Clamp((point.Y / h - 0.5) * 2.0, -1.0, 1.0);
        _targetY = nx * MaxTiltY;
        _targetX = -ny * MaxTiltX;
        EnsureAdorner();
        _adorner?.SetPointer(point);
        _adorner?.FadeSheenTo(0.82);
        StartTilt();
    }

    private void OnMouseLeave(object sender, MouseEventArgs e)
    {
        _targetX = 0;
        _targetY = 0;
        _adorner?.FadeSheenTo(0.0);
        StartTilt();
    }

    private void OnMouseUp(object sender, MouseButtonEventArgs e)
    {
        _targetX = 0;
        _targetY = 0;
        StartTilt();
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        _adorner?.InvalidateVisual();
        ApplyTilt();
    }

    private void StartTilt()
    {
        if (_ticking || _disposed) return;
        _ticking = true;
        MotionRuntime.Subscribe(_tick);
    }

    private void StopTilt()
    {
        if (!_ticking) return;
        _ticking = false;
        MotionRuntime.Unsubscribe(_tick);
        _rotX = _rotY = _velX = _velY = 0;
        _targetX = _targetY = 0;
        _border.RenderTransform = null;
    }

    private void OnTick(double dt)
    {
        if (_disposed) return;
        _velX += ((_targetX - _rotX) * Stiffness - _velX * Damping) * dt;
        _velY += ((_targetY - _rotY) * Stiffness - _velY * Damping) * dt;
        _rotX += _velX * dt;
        _rotY += _velY * dt;
        ApplyTilt();
        if (_targetX == 0 && _targetY == 0 && Math.Abs(_rotX) < 0.015 && Math.Abs(_rotY) < 0.015 && Math.Abs(_velX) < 0.03 && Math.Abs(_velY) < 0.03)
        {
            _rotX = _rotY = _velX = _velY = 0;
            _border.RenderTransform = null;
            StopTilt();
        }
    }

    private void ApplyTilt()
    {
        if (_disposed) return;
        if (Math.Abs(_rotX) < 0.001 && Math.Abs(_rotY) < 0.001)
        {
            _border.RenderTransform = null;
            return;
        }
        // WPF desktop has no Matrix3DProjection on UIElement, so use the projected rotation basis
        // (yaw compresses X, pitch compresses Y, cross-axis skew supplies depth coupling).
        var yaw = _rotY * Math.PI / 180.0;
        var pitch = _rotX * Math.PI / 180.0;
        var scaleX = Math.Max(0.88, Math.Cos(yaw));
        var scaleY = Math.Max(0.88, Math.Cos(pitch));
        var crossSkew = Math.Atan(Math.Tan(yaw) * Math.Sin(pitch)) * 180.0 / Math.PI;
        var depthLift = 1.0 + 0.006 * Math.Abs(Math.Sin(yaw) * Math.Sin(pitch));
        if (_tiltGroup == null)
        {
            _tiltSkew = new SkewTransform();
            _tiltScale = new ScaleTransform();
            _tiltGroup = new TransformGroup();
            _tiltGroup.Children.Add(_tiltSkew);
            _tiltGroup.Children.Add(_tiltScale);
            _border.RenderTransformOrigin = new Point(0.5, 0.5);
        }
        _tiltSkew!.AngleX = 0;
        _tiltSkew.AngleY = crossSkew;
        _tiltScale!.ScaleX = scaleX * depthLift;
        _tiltScale.ScaleY = scaleY * depthLift;
        if (!ReferenceEquals(_border.RenderTransform, _tiltGroup)) _border.RenderTransform = _tiltGroup;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        StopTilt();
        _border.Loaded -= OnLoaded;
        _border.Unloaded -= OnUnloaded;
        _border.IsVisibleChanged -= OnIsVisibleChanged;
        _border.MouseEnter -= OnMouseEnter;
        _border.MouseMove -= OnMouseMove;
        _border.MouseLeave -= OnMouseLeave;
        _border.MouseLeftButtonUp -= OnMouseUp;
        _border.SizeChanged -= OnSizeChanged;
        if (_adorner != null)
        {
            AdornerLayer.GetAdornerLayer(_border)?.Remove(_adorner);
            _adorner = null;
        }
        _border.RenderTransform = null;
    }
}

internal sealed class FlCardFxAdorner : Adorner
{
    private readonly Border _border;
    private Point _pointer;
    private bool _hasPointer;
    private readonly RadialGradientBrush _sheenBrush;

    public static readonly DependencyProperty SheenOpacityProperty = DependencyProperty.Register(
        nameof(SheenOpacity), typeof(double), typeof(FlCardFxAdorner), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public double SheenOpacity
    {
        get => (double)GetValue(SheenOpacityProperty);
        set => SetValue(SheenOpacityProperty, value);
    }

    public FlCardFxAdorner(Border border) : base(border)
    {
        _border = border;
        IsHitTestVisible = false;
        _sheenBrush = new RadialGradientBrush
        {
            MappingMode = BrushMappingMode.Absolute,
            RadiusX = 168,
            RadiusY = 168
        };
        _sheenBrush.GradientStops.Add(new GradientStop(Color.FromArgb(27, 231, 241, 255), 0));
        _sheenBrush.GradientStops.Add(new GradientStop(Color.FromArgb(10, 184, 217, 255), 0.45));
        _sheenBrush.GradientStops.Add(new GradientStop(Color.FromArgb(0, 184, 217, 255), 1));
    }

    public void SetPointer(Point point)
    {
        _pointer = point;
        _hasPointer = true;
        _sheenBrush.Center = point;
        _sheenBrush.GradientOrigin = point;
        InvalidateVisual();
    }

    public void FadeSheenTo(double opacity)
    {
        BeginAnimation(SheenOpacityProperty, new DoubleAnimation(opacity, TimeSpan.FromMilliseconds(220))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        });
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);
        var w = AdornedElement.RenderSize.Width;
        var h = AdornedElement.RenderSize.Height;
        if (w <= 1 || h <= 1 || !_hasPointer || SheenOpacity <= 0.001) return;
        var rect = new Rect(0, 0, w, h);
        var radius = Math.Max(0, _border.CornerRadius.TopLeft);

        // Soft radial reflection follows the pointer and is clipped to the rounded reading surface.
        drawingContext.PushClip(new RectangleGeometry(rect, radius, radius));
        drawingContext.PushOpacity(SheenOpacity);
        drawingContext.DrawRectangle(_sheenBrush, null, rect);
        drawingContext.Pop();
        drawingContext.Pop();
    }
}

/// <summary>Animates CornerRadius smoothly with the same fluid easing as size.</summary>
public sealed class CornerRadiusAnimation : AnimationTimeline
{
    public CornerRadius? From { get; set; }
    public CornerRadius? To { get; set; }
    public IEasingFunction? EasingFunction { get; set; }
    public override Type TargetPropertyType => typeof(CornerRadius);
    protected override Freezable CreateInstanceCore() => new CornerRadiusAnimation();

    public override object GetCurrentValue(object defaultOriginValue, object defaultDestinationValue, AnimationClock animationClock)
    {
        if (animationClock == null) return defaultDestinationValue;
        var from = From ?? (defaultOriginValue is CornerRadius origin ? origin : new CornerRadius(0));
        var to = To ?? (defaultDestinationValue is CornerRadius dest ? dest : from);
        var progress = animationClock.CurrentProgress ?? 0;
        if (EasingFunction != null) progress = EasingFunction.Ease(progress);
        return new CornerRadius(
            from.TopLeft + (to.TopLeft - from.TopLeft) * progress,
            from.TopRight + (to.TopRight - from.TopRight) * progress,
            from.BottomRight + (to.BottomRight - from.BottomRight) * progress,
            from.BottomLeft + (to.BottomLeft - from.BottomLeft) * progress);
    }
}

/// <summary>Staggered spring-up entrance for list and button children. Attach to ItemsControl or Panel.</summary>
public static class FlStagger
{
    private static readonly ConditionalWeakTable<FrameworkElement, StaggerState> States = new();

    public static readonly DependencyProperty EnabledProperty = DependencyProperty.RegisterAttached(
        "Enabled", typeof(bool), typeof(FlStagger), new PropertyMetadata(false, OnEnabledChanged));

    public static readonly DependencyProperty IntervalProperty = DependencyProperty.RegisterAttached(
        "Interval", typeof(int), typeof(FlStagger), new PropertyMetadata(42));

    public static void SetEnabled(DependencyObject element, bool value) => element.SetValue(EnabledProperty, value);
    public static bool GetEnabled(DependencyObject element) => (bool)element.GetValue(EnabledProperty);
    public static void SetInterval(DependencyObject element, int value) => element.SetValue(IntervalProperty, value);
    public static int GetInterval(DependencyObject element) => (int)element.GetValue(IntervalProperty);

    private static void OnEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not FrameworkElement host) return;
        if ((bool)e.NewValue)
        {
            if (States.TryGetValue(host, out _)) return;
            var state = new StaggerState(host);
            States.Add(host, state);
            state.Attach();
        }
        else if (States.TryGetValue(host, out var state))
        {
            state.Dispose();
            States.Remove(host);
        }
    }

    private sealed class StaggerState : IDisposable
    {
        private readonly FrameworkElement _host;
        private int _token;
        private bool _handledForVisibility;

        public StaggerState(FrameworkElement host) => _host = host;

        public void Attach()
        {
            _host.Loaded += OnLoaded;
            _host.IsVisibleChanged += OnVisibleChanged;
            if (_host.IsLoaded && _host.IsVisible) Schedule();
        }

        public void Dispose()
        {
            _token++;
            _host.Loaded -= OnLoaded;
            _host.IsVisibleChanged -= OnVisibleChanged;
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            if (_host.IsVisible) Schedule();
        }

        private void OnVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if ((bool)e.NewValue)
            {
                Schedule();
            }
            else
            {
                _token++;
                _handledForVisibility = false;
            }
        }

        private void Schedule()
        {
            // Loaded and IsVisibleChanged can both fire for one entrance; queue only one cascade.
            if (_handledForVisibility || !_host.IsVisible) return;
            _handledForVisibility = true;
            // Hide synchronously before WPF paints this visibility change. The queued animation then fades
            // these already-hidden children in once, preventing the initial visible flash + second fade.
            PrepareHidden();
            var token = ++_token;
            _host.Dispatcher.BeginInvoke(new Action(() =>
            {
                if (token != _token || !_host.IsVisible)
                {
                    if (token == _token) _handledForVisibility = false;
                    return;
                }
                Play();
            }), DispatcherPriority.ContextIdle);
        }

        private List<UIElement> CollectItems()
        {
            var items = new List<UIElement>();
            if (_host is ItemsControl control)
            {
                for (var i = 0; i < control.Items.Count; i++)
                    if (control.ItemContainerGenerator.ContainerFromIndex(i) is UIElement element) items.Add(element);
            }
            else if (_host is Panel panel)
            {
                foreach (UIElement element in panel.Children) items.Add(element);
            }
            return items;
        }

        private void PrepareHidden()
        {
            var items = CollectItems();
            var count = Math.Min(items.Count, 18);
            for (var i = 0; i < count; i++)
            {
                if (items[i] is not FrameworkElement fe || !fe.IsVisible) continue;
                fe.BeginAnimation(UIElement.OpacityProperty, null);
                fe.Opacity = 0;
                var translate = fe.RenderTransform as TranslateTransform;
                if (translate == null || translate.IsFrozen)
                {
                    translate = new TranslateTransform(0, 16);
                    fe.RenderTransform = translate;
                }
                translate.BeginAnimation(TranslateTransform.YProperty, null);
                translate.Y = 16;
            }
        }

        private void Play()
        {
            var items = new List<UIElement>();
            if (_host is ItemsControl control)
            {
                for (var i = 0; i < control.Items.Count; i++)
                    if (control.ItemContainerGenerator.ContainerFromIndex(i) is UIElement element) items.Add(element);
            }
            else if (_host is Panel panel)
            {
                foreach (UIElement element in panel.Children) items.Add(element);
            }
            var interval = Math.Clamp(GetInterval(_host), 12, 120);
            // Only the first visible wave is animated; offscreen rows stay static to keep the UI fluid.
            var animatedCount = Math.Min(items.Count, 18);
            for (var i = 0; i < animatedCount; i++)
            {
                var child = items[i];
                if (child is not FrameworkElement fe || !fe.IsVisible) continue;
                var delay = TimeSpan.FromMilliseconds(Math.Min(i, 18) * interval);
                var distance = 16.0;
                child.BeginAnimation(UIElement.OpacityProperty, null);
                child.Opacity = 0;
                var translate = child.RenderTransform as TranslateTransform;
                if (translate == null || translate.IsFrozen)
                {
                    translate = new TranslateTransform(0, distance);
                    child.RenderTransform = translate;
                }
                translate.BeginAnimation(TranslateTransform.YProperty, null);
                translate.Y = distance;
                var fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(320))
                {
                    BeginTime = delay,
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
                };
                child.BeginAnimation(UIElement.OpacityProperty, fade);
                var slide = new DoubleAnimation(distance, 0, TimeSpan.FromMilliseconds(470))
                {
                    BeginTime = delay,
                    EasingFunction = new BackEase { Amplitude = 0.3, EasingMode = EasingMode.EaseOut }
                };
                translate.BeginAnimation(TranslateTransform.YProperty, slide);
            }
        }
    }
}
