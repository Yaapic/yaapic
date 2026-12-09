using System.Collections.Specialized;
using System.ComponentModel;
using System.Numerics;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.System;
using Windows.UI.Core;
using Yaapic.Core.Flows.Canvas;
using Yaapic.ViewModels.Flows;
using Path = Microsoft.UI.Xaml.Shapes.Path;

namespace Yaapic.App.WinUI.Views;

/// <summary>
/// Draws a <see cref="FlowCanvasViewModel"/> (dotted grid, edges, pending edge, nodes with ports and run badges) and forwards pointer and
/// key events to it in screen pixels; every interaction decision belongs to the view model.
/// </summary>
public sealed partial class FlowCanvas : UserControl
{
    /// <summary>Identifies the <see cref="ViewModel"/> dependency property.</summary>
    public static readonly DependencyProperty ViewModelProperty = DependencyProperty.Register(
        nameof(ViewModel), typeof(FlowCanvasViewModel), typeof(FlowCanvas),
        new PropertyMetadata(null, (d, _) => ((FlowCanvas)d).OnViewModelChanged()));

    private const double DotMinZoom = 0.5;

    private readonly Dictionary<FlowEdgeViewModel, EdgeShape> _edges = [];
    private readonly EdgeShape _pending;
    private FlowCanvasBrushes _brushes = FlowCanvasBrushes.For(false);
    private FlowCanvasViewModel? _attached;
    private readonly Windows.UI.ViewManagement.UISettings _uiSettings = new();
    private bool _pressed;
    private Point _last;
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _dashTimer;
    private long _dashStart;

    /// <summary>Initializes the canvas.</summary>
    public FlowCanvas()
    {
        InitializeComponent();
        _pending = new EdgeShape(PendingPath);
        Loaded += (_, _) =>
        {
            ApplyBrushes();
            Attach(ViewModel);
        };
        Unloaded += (_, _) => Attach(null);
        ActualThemeChanged += (_, _) => ApplyBrushes();
        _uiSettings.AnimationsEnabledChanged += (_, _) => DispatcherQueue.TryEnqueue(SyncReduceMotion);
        SizeChanged += OnSizeChanged;
        PointerPressed += OnPointerPressed;
        PointerMoved += OnPointerMoved;
        PointerReleased += OnPointerReleased;
        PointerCaptureLost += OnPointerCaptureLost;
        PointerExited += (_, _) => _attached?.PointerExited();
        PointerWheelChanged += OnPointerWheelChanged;
        DoubleTapped += OnDoubleTapped;
        KeyDown += OnKeyDown;
        ContextRequested += OnContextRequested;
    }

    /// <summary>Raised with a position in canvas pixels when the user opens the context menu: right click, the Menu key or Shift+F10.</summary>
    public event EventHandler<Windows.Foundation.Point>? ContextMenuRequested;

    /// <summary>Gets or sets the canvas view model drawn by the control.</summary>
    public FlowCanvasViewModel? ViewModel
    {
        get => (FlowCanvasViewModel?)GetValue(ViewModelProperty);
        set => SetValue(ViewModelProperty, value);
    }

    private static FlowModifiers Modifiers(VirtualKeyModifiers modifiers) =>
        (modifiers.HasFlag(VirtualKeyModifiers.Shift) ? FlowModifiers.Shift : FlowModifiers.None)
        | (modifiers.HasFlag(VirtualKeyModifiers.Control) ? FlowModifiers.Control : FlowModifiers.None)
        | (modifiers.HasFlag(VirtualKeyModifiers.Menu) ? FlowModifiers.Alt : FlowModifiers.None);

    internal static FlowModifiers HeldModifiers() =>
        (IsDown(VirtualKey.Shift) ? FlowModifiers.Shift : FlowModifiers.None)
        | (IsDown(VirtualKey.Control) ? FlowModifiers.Control : FlowModifiers.None)
        | (IsDown(VirtualKey.Menu) ? FlowModifiers.Alt : FlowModifiers.None);

    internal static bool IsDown(VirtualKey key) => InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(CoreVirtualKeyStates.Down);

    private const int OemPlus = 0xBB;
    private const int OemMinus = 0xBD;

    internal static FlowKey? MapKey(VirtualKey key) => key switch
    {
        VirtualKey.Delete => FlowKey.Delete,
        VirtualKey.Left => FlowKey.Left,
        VirtualKey.Right => FlowKey.Right,
        VirtualKey.Up => FlowKey.Up,
        VirtualKey.Down => FlowKey.Down,
        VirtualKey.Tab => FlowKey.Tab,
        VirtualKey.C => FlowKey.C,
        VirtualKey.X => FlowKey.X,
        VirtualKey.V => FlowKey.V,
        VirtualKey.Z => FlowKey.Z,
        VirtualKey.Y => FlowKey.Y,
        VirtualKey.A => FlowKey.A,
        VirtualKey.S => FlowKey.S,
        VirtualKey.Enter => FlowKey.Enter,
        VirtualKey.F2 => FlowKey.F2,
        VirtualKey.F5 => FlowKey.F5,
        VirtualKey.Number0 or VirtualKey.NumberPad0 => FlowKey.Zero,
        VirtualKey.Add or (VirtualKey)OemPlus => FlowKey.Plus,
        VirtualKey.Subtract or (VirtualKey)OemMinus => FlowKey.Minus,
        _ => null,
    };

    private void OnViewModelChanged()
    {
        Bindings.Update();
        if (IsLoaded)
        {
            Attach(ViewModel);
        }
    }

    private void Attach(FlowCanvasViewModel? vm)
    {
        if (_attached is { } old)
        {
            old.PropertyChanged -= OnCanvasChanged;
            old.Edges.CollectionChanged -= OnEdgesChanged;
            ClearEdges();
            StopDashTimer();
        }

        _attached = vm;
        _pressed = false;
        if (vm is null)
        {
            return;
        }

        vm.PropertyChanged += OnCanvasChanged;
        SyncReduceMotion();
        vm.Edges.CollectionChanged += OnEdgesChanged;
        foreach (var edge in vm.Edges)
        {
            AddEdge(edge);
        }

        UpdatePending();
        ShowOverlays();
        if (ActualWidth > 0 && ActualHeight > 0)
        {
            vm.SetViewportSize(ActualWidth, ActualHeight);
        }

        UpdateViewport();
        UpdateDashTimer();
    }

    private void SyncReduceMotion()
    {
        if (_attached is { } vm)
        {
            vm.ReduceMotion = !_uiSettings.AnimationsEnabled;
            NodeHost.SetMotion(vm.IsRunAnimated, vm.ReduceMotion);
        }
    }

    // Code lookups only see the application theme, so the brushes come from the dictionary of the displayed theme.
    private void ApplyBrushes()
    {
        _brushes = FlowCanvasBrushes.For(ActualTheme == ElementTheme.Light);
        Root.Background = _brushes.Background;
        GridDots.Stroke = _brushes.Dots;
        PendingPath.Stroke = _brushes.Accent;
        MarqueeBox.BorderBrush = MarqueeFill.Fill = _brushes.Accent;
        PortHintBox.Background = _brushes.Card;
        PortHintBox.BorderBrush = _brushes.Border;
        PortHintText.Foreground = _brushes.Muted;
        foreach (var (edge, shape) in _edges)
        {
            ApplyEdgeStroke(edge, shape.Path);
        }

        NodeHost.Brushes = _brushes;
    }

    private void OnCanvasChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(FlowCanvasViewModel.Zoom) or nameof(FlowCanvasViewModel.OffsetX) or nameof(FlowCanvasViewModel.OffsetY):
                UpdateViewport();
                break;
            case nameof(FlowCanvasViewModel.PendingEdge):
                UpdatePending();
                break;
            case nameof(FlowCanvasViewModel.Marquee) or nameof(FlowCanvasViewModel.PortHint):
                ShowOverlays();
                break;
            case nameof(FlowCanvasViewModel.IsRunAnimated) or nameof(FlowCanvasViewModel.ReduceMotion):
                NodeHost.SetMotion(((FlowCanvasViewModel)sender!).IsRunAnimated, ((FlowCanvasViewModel)sender).ReduceMotion);
                UpdateDashTimer();
                break;
        }
    }

    private void UpdateViewport()
    {
        if (_attached is not { } vm)
        {
            return;
        }

        // A composition matrix scales the already rasterised content on the GPU; a XAML RenderTransform re-rasterises every node on
        // each zoom step (4 fps in M9-03). Text is slightly soft above zoom 1, accepted.
        ElementCompositionPreview.GetElementVisual(ContentLayer).TransformMatrix =
            Matrix4x4.CreateScale((float)vm.Zoom) * Matrix4x4.CreateTranslation((float)vm.OffsetX, (float)vm.OffsetY, 0);
        NodeHost.Zoom = vm.Zoom;
        foreach (var (edge, shape) in _edges)
        {
            ApplyEdgeStroke(edge, shape.Path);
        }

        DrawDots(vm);
    }

    // One horizontal line per grid row with a zero-length round dash every grid step, for the visible area only.
    private void DrawDots(FlowCanvasViewModel vm)
    {
        if (vm.Zoom < DotMinZoom || ActualWidth <= 0)
        {
            GridDots.Visibility = Visibility.Collapsed;
            return;
        }

        GridDots.Visibility = Visibility.Visible;
        var step = FlowGeometry.Grid * vm.Zoom;
        GridDots.StrokeDashArray = [0, step / GridDots.StrokeThickness];
        var x0 = (vm.OffsetX % step) - step;
        var group = new GeometryGroup();
        for (var y = (vm.OffsetY % step) - step; y < ActualHeight + step; y += step)
        {
            group.Children.Add(new LineGeometry { StartPoint = new Point(x0, y), EndPoint = new Point(ActualWidth + step, y) });
        }

        GridDots.Data = group;
    }

    private void ShowOverlays()
    {
        MarqueeBox.Visibility = _attached?.Marquee is null ? Visibility.Collapsed : Visibility.Visible;
        if (_attached?.Marquee is { } r)
        {
            MarqueeBox.Margin = new Thickness(r.X, r.Y, 0, 0);
            MarqueeBox.Width = r.Width;
            MarqueeBox.Height = r.Height;
        }

        PortHintBox.Visibility = _attached?.PortHint is null ? Visibility.Collapsed : Visibility.Visible;
        if (_attached?.PortHint is { } hint)
        {
            PortHintText.Text = hint.Text;
            PortHintBox.Margin = new Thickness(hint.Position.X + 10, hint.Position.Y - 10, 0, 0);
        }
    }

    private void UpdatePending()
    {
        if (_attached?.PendingEdge is { } curve)
        {
            _pending.SetCurve(curve);
            PendingPath.Visibility = Visibility.Visible;
        }
        else
        {
            PendingPath.Visibility = Visibility.Collapsed;
        }
    }

    private void OnEdgesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Move)
        {
            return;
        }

        if (e.Action == NotifyCollectionChangedAction.Reset)
        {
            ClearEdges();
            foreach (var edge in _attached?.Edges ?? [])
            {
                AddEdge(edge);
            }

            return;
        }

        foreach (FlowEdgeViewModel edge in e.OldItems ?? Array.Empty<FlowEdgeViewModel>())
        {
            RemoveEdge(edge);
        }

        foreach (FlowEdgeViewModel edge in e.NewItems ?? Array.Empty<FlowEdgeViewModel>())
        {
            AddEdge(edge);
        }
    }

    private void AddEdge(FlowEdgeViewModel edge)
    {
        if (_edges.ContainsKey(edge))
        {
            return;
        }

        var shape = new EdgeShape(new Path());
        shape.SetCurve(edge.Curve);
        ApplyEdgeStroke(edge, shape.Path);
        AutomationProperties.SetName(shape.Path, edge.AccessibleName);
        edge.PropertyChanged += OnEdgeChanged;
        _edges[edge] = shape;
        EdgeLayer.Children.Add(shape.Path);
        UpdateDashTimer();
    }

    private void RemoveEdge(FlowEdgeViewModel edge)
    {
        if (_edges.Remove(edge, out var shape))
        {
            edge.PropertyChanged -= OnEdgeChanged;
            EdgeLayer.Children.Remove(shape.Path);
            UpdateDashTimer();
        }
    }

    private void ClearEdges()
    {
        foreach (var edge in _edges.Keys)
        {
            edge.PropertyChanged -= OnEdgeChanged;
        }

        _edges.Clear();
        EdgeLayer.Children.Clear();
    }

    private void OnEdgeChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is not FlowEdgeViewModel edge || !_edges.TryGetValue(edge, out var shape))
        {
            return;
        }

        switch (e.PropertyName)
        {
            case nameof(FlowEdgeViewModel.Curve):
                shape.SetCurve(edge.Curve);
                break;
            case nameof(FlowEdgeViewModel.IsSelected) or nameof(FlowEdgeViewModel.RunState) or nameof(FlowEdgeViewModel.RunStateText):
                ApplyEdgeStroke(edge, shape.Path);
                UpdateDashTimer();
                break;
            case nameof(FlowEdgeViewModel.AccessibleName):
                AutomationProperties.SetName(shape.Path, edge.AccessibleName);
                break;
        }
    }

    private void ApplyEdgeStroke(FlowEdgeViewModel edge, Path path)
    {
        var state = edge.RunState;
        var active = state == FlowEdgeRunState.Active;
        path.Stroke = edge.IsSelected || active ? _brushes.Accent
            : state == FlowEdgeRunState.Taken ? _brushes.Ok
            : state == FlowEdgeRunState.Failed ? _brushes.Error
            : _brushes.Muted;
        var thickness = edge.IsSelected || active ? 3.0 : 2.0;
        // The layer is scaled by the zoom: dividing keeps the arrival readable at low zoom (floor = the base thickness).
        if (active || state == FlowEdgeRunState.Taken)
        {
            thickness *= Math.Max(1, 1 / (_attached?.Zoom ?? 1));
        }

        path.StrokeThickness = thickness;
        path.Opacity = state == FlowEdgeRunState.NotTaken ? FlowRunMotion.NotReachedOpacity : 1;
        path.StrokeDashArray = active ? [.. FlowRunMotion.ActiveDash] : null;
        AutomationProperties.SetItemStatus(path, edge.RunStateText);
    }

    private void UpdateDashTimer()
    {
        var need = _attached is { IsRunAnimated: true, ReduceMotion: false }
            && _edges.Keys.Any(e => e.RunState == FlowEdgeRunState.Active);
        if (!need)
        {
            StopDashTimer();
            return;
        }

        if (_dashTimer is null)
        {
            _dashTimer = DispatcherQueue.CreateTimer();
            _dashTimer.Interval = TimeSpan.FromMilliseconds(16);
            _dashTimer.Tick += (_, _) => MarchDashes();
            _dashStart = Environment.TickCount64;
        }

        _dashTimer.Start();
    }

    private void StopDashTimer() => _dashTimer?.Stop();

    // One dash period (dash + gap, in stroke widths) travels toward the target in DashPeriodMs.
    private void MarchDashes()
    {
        var period = FlowRunMotion.ActiveDash.Sum();
        var phase = (Environment.TickCount64 - _dashStart) % FlowRunMotion.DashPeriodMs / (double)FlowRunMotion.DashPeriodMs;
        foreach (var (edge, shape) in _edges)
        {
            if (edge.RunState == FlowEdgeRunState.Active)
            {
                shape.Path.StrokeDashOffset = -phase * period;
            }
        }
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        Root.Clip = new RectangleGeometry { Rect = new Rect(0, 0, e.NewSize.Width, e.NewSize.Height) };
        _attached?.SetViewportSize(e.NewSize.Width, e.NewSize.Height);
        if (_attached is { } vm)
        {
            DrawDots(vm);
        }
    }

    private void OnPointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (_attached is not { } vm)
        {
            return;
        }

        Focus(FocusState.Pointer);
        var point = e.GetCurrentPoint(this);
        var props = point.Properties;
        var button = props.IsMiddleButtonPressed ? FlowPointerButton.Middle
            : props.IsRightButtonPressed ? FlowPointerButton.Right
            : FlowPointerButton.Left;
        _last = point.Position;
        // A right press is left unhandled and uncaptured so the context menu request still follows it.
        if (button == FlowPointerButton.Right)
        {
            vm.PointerPressed(_last.X, _last.Y, button, Modifiers(e.KeyModifiers));
            return;
        }

        _pressed = CapturePointer(e.Pointer);
        vm.PointerPressed(_last.X, _last.Y, button, Modifiers(e.KeyModifiers));
        e.Handled = true;
    }

    // A pointer request carries its position; the Menu key and Shift+F10 carry none, so the menu opens on the selected node.
    private void OnContextRequested(UIElement sender, ContextRequestedEventArgs args)
    {
        if (_attached is not { } vm)
        {
            return;
        }

        var keyboard = vm.KeyboardContextPoint();
        var position = args.TryGetPosition(this, out var p) ? p : new Windows.Foundation.Point(keyboard.X, keyboard.Y);
        ContextMenuRequested?.Invoke(this, position);
        args.Handled = true;
    }

    // Moves without a press are forwarded too: the view model shows the label of a hovered port.
    private void OnPointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (_attached is not { } vm)
        {
            return;
        }

        _last = e.GetCurrentPoint(this).Position;
        vm.PointerMoved(_last.X, _last.Y);
        e.Handled = _pressed;
    }

    private void OnPointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (!_pressed || _attached is not { } vm)
        {
            return;
        }

        // Cleared before the release so the capture-lost event it raises does not end the gesture twice.
        _pressed = false;
        _last = e.GetCurrentPoint(this).Position;
        ReleasePointerCapture(e.Pointer);
        vm.PointerReleased(_last.X, _last.Y);
        e.Handled = true;
    }

    private void OnPointerCaptureLost(object sender, PointerRoutedEventArgs e)
    {
        if (_pressed && _attached is { } vm)
        {
            _pressed = false;
            vm.PointerReleased(_last.X, _last.Y);
        }
    }

    // A double click on a node opens what it calls (the section decides: sub-flow or request).
    private void OnDoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        if (_attached is { } vm)
        {
            var point = e.GetPosition(this);
            vm.Activate(point.X, point.Y);
            e.Handled = true;
        }
    }

    private void OnPointerWheelChanged(object sender, PointerRoutedEventArgs e)
    {
        if (_attached is not { } vm)
        {
            return;
        }

        var point = e.GetCurrentPoint(this);
        vm.PointerWheel(point.Properties.MouseWheelDelta, point.Position.X, point.Position.Y);
        e.Handled = true;
    }

    private void OnKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (_attached is not { } vm || MapKey(e.Key) is not { } key)
        {
            return;
        }

        e.Handled = vm.KeyDown(key, HeldModifiers());
    }

    /// <summary>A Bézier path whose figure and segment are updated in place.</summary>
    private sealed class EdgeShape
    {
        private readonly PathFigure _figure = new();
        private readonly BezierSegment _segment = new();

        public EdgeShape(Path path)
        {
            Path = path;
            _figure.Segments.Add(_segment);
            path.Data = new PathGeometry { Figures = { _figure } };
        }

        public Path Path { get; }

        public void SetCurve(FlowBezier curve)
        {
            _figure.StartPoint = new Point(curve.P0.X, curve.P0.Y);
            _segment.Point1 = new Point(curve.P1.X, curve.P1.Y);
            _segment.Point2 = new Point(curve.P2.X, curve.P2.Y);
            _segment.Point3 = new Point(curve.P3.X, curve.P3.Y);
        }
    }
}
