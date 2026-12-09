using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Yaapic.ViewModels.Flows;

namespace Yaapic.App.Avalonia.Views;

/// <summary>
/// Draws a <see cref="FlowCanvasViewModel"/> (dotted grid, edges, pending edge, nodes with ports and run badges) and forwards pointer and
/// key events to it in screen pixels; every interaction decision belongs to the view model.
/// </summary>
public sealed partial class FlowCanvas : UserControl
{
    /// <summary>Identifies the <see cref="ViewModel"/> property.</summary>
    public static readonly StyledProperty<FlowCanvasViewModel?> ViewModelProperty =
        AvaloniaProperty.Register<FlowCanvas, FlowCanvasViewModel?>(nameof(ViewModel));

    private FlowCanvasViewModel? _attached;
    private bool _pressed;
    private Point _last;

    static FlowCanvas() => ViewModelProperty.Changed.AddClassHandler<FlowCanvas>((canvas, _) => canvas.Attach(canvas.ViewModel));

    /// <summary>Initializes the canvas.</summary>
    public FlowCanvas()
    {
        InitializeComponent();
        PointerCaptureLost += OnPointerCaptureLost;
        ContextRequested += OnContextRequested;
    }

    /// <summary>Raised with a position in canvas pixels when the user opens the context menu: right click, the Menu key or Shift+F10.</summary>
    public event EventHandler<Point>? ContextMenuRequested;

    /// <summary>Gets or sets the canvas view model drawn by the control.</summary>
    public FlowCanvasViewModel? ViewModel
    {
        get => GetValue(ViewModelProperty);
        set => SetValue(ViewModelProperty, value);
    }

    internal static FlowModifiers Modifiers(KeyModifiers modifiers) =>
        (modifiers.HasFlag(KeyModifiers.Shift) ? FlowModifiers.Shift : FlowModifiers.None)
        | (modifiers.HasFlag(KeyModifiers.Control) ? FlowModifiers.Control : FlowModifiers.None)
        | (modifiers.HasFlag(KeyModifiers.Alt) ? FlowModifiers.Alt : FlowModifiers.None);

    internal static FlowKey? MapKey(Key key) => key switch
    {
        Key.Delete => FlowKey.Delete,
        Key.Left => FlowKey.Left,
        Key.Right => FlowKey.Right,
        Key.Up => FlowKey.Up,
        Key.Down => FlowKey.Down,
        Key.Tab => FlowKey.Tab,
        Key.C => FlowKey.C,
        Key.X => FlowKey.X,
        Key.V => FlowKey.V,
        Key.Z => FlowKey.Z,
        Key.Y => FlowKey.Y,
        Key.A => FlowKey.A,
        Key.S => FlowKey.S,
        Key.Enter => FlowKey.Enter,
        Key.F2 => FlowKey.F2,
        Key.F5 => FlowKey.F5,
        Key.D0 or Key.NumPad0 => FlowKey.Zero,
        Key.OemPlus or Key.Add => FlowKey.Plus,
        Key.OemMinus or Key.Subtract => FlowKey.Minus,
        _ => null,
    };

    /// <inheritdoc />
    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        _attached?.SetViewportSize(e.NewSize.Width, e.NewSize.Height);
    }

    /// <inheritdoc />
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (_attached is not { } vm)
        {
            return;
        }

        Focus();
        var point = e.GetCurrentPoint(this);
        var props = point.Properties;
        var button = props.IsMiddleButtonPressed ? FlowPointerButton.Middle
            : props.IsRightButtonPressed ? FlowPointerButton.Right
            : FlowPointerButton.Left;
        e.Pointer.Capture(this);
        _pressed = true;
        _last = point.Position;
        vm.PointerPressed(_last.X, _last.Y, button, Modifiers(e.KeyModifiers));
        if (button == FlowPointerButton.Left && e.ClickCount == 2)
        {
            vm.Activate(_last.X, _last.Y);
        }

        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_attached is not { } vm)
        {
            return;
        }

        // Moves without a press are forwarded too: the view model shows the label of a hovered port.
        _last = e.GetPosition(this);
        vm.PointerMoved(_last.X, _last.Y);
        e.Handled = _pressed;
    }

    /// <inheritdoc />
    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        _attached?.PointerExited();
    }

    /// <inheritdoc />
    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (!_pressed || _attached is not { } vm)
        {
            return;
        }

        // Cleared before the release so the capture-lost event it raises does not end the gesture twice.
        _pressed = false;
        _last = e.GetPosition(this);
        e.Pointer.Capture(null);
        vm.PointerReleased(_last.X, _last.Y);
        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        if (_attached is not { } vm)
        {
            return;
        }

        var position = e.GetPosition(this);
        vm.PointerWheel(e.Delta.Y * 120, position.X, position.Y);
        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        // Tab cycles nodes while the flow has nodes, so Escape (Shift+Escape backwards) is the keyboard way out of the canvas.
        if (e.Key == Key.Escape)
        {
            var direction = e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? NavigationDirection.Previous : NavigationDirection.Next;
            e.Handled = TopLevel.GetTopLevel(this)?.FocusManager?.TryMoveFocus(direction) == true;
            return;
        }

        if (_attached is not { } vm || MapKey(e.Key) is not { } key)
        {
            return;
        }

        e.Handled = vm.KeyDown(key, Modifiers(e.KeyModifiers));
    }

    // A pointer request carries its position; the Menu key and Shift+F10 carry none, so the menu opens on the selected node.
    private void OnContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        if (_attached is not { } vm)
        {
            return;
        }

        var point = e.TryGetPosition(this, out var p) ? p : new Point(vm.KeyboardContextPoint().X, vm.KeyboardContextPoint().Y);
        ContextMenuRequested?.Invoke(this, point);
        e.Handled = true;
    }

    // On capture loss during a gesture the release is forwarded at the last position so a drag or connection ends.
    private void OnPointerCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        if (_pressed && _attached is { } vm)
        {
            _pressed = false;
            vm.PointerReleased(_last.X, _last.Y);
        }
    }

    private void Attach(FlowCanvasViewModel? vm)
    {
        if (_attached is { } old)
        {
            old.PropertyChanged -= OnCanvasChanged;
        }

        _attached = vm;
        _pressed = false;
        Edges.ViewModel = vm;
        NodeHost.ItemsSource = vm?.Nodes;
        EdgeMirror.ItemsSource = vm?.Edges;
        ShowOverlays();
        if (vm is null)
        {
            return;
        }

        vm.PropertyChanged += OnCanvasChanged;
        // shortcut: Avalonia exposes no reduced-motion setting, the environment variable is the only source; upgrade when it does.
        vm.ReduceMotion = Environment.GetEnvironmentVariable("YAAPIC_REDUCE_MOTION") is "1" or "true";
        if (Bounds.Width > 0 && Bounds.Height > 0)
        {
            vm.SetViewportSize(Bounds.Width, Bounds.Height);
        }

        UpdateViewport();
    }

    private void OnCanvasChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(FlowCanvasViewModel.Zoom) or nameof(FlowCanvasViewModel.OffsetX) or nameof(FlowCanvasViewModel.OffsetY))
        {
            UpdateViewport();
        }
        else if (e.PropertyName is nameof(FlowCanvasViewModel.Marquee) or nameof(FlowCanvasViewModel.PortHint))
        {
            ShowOverlays();
        }
    }

    private void ShowOverlays()
    {
        MarqueeBox.IsVisible = _attached?.Marquee is not null;
        if (_attached?.Marquee is { } r)
        {
            MarqueeBox.Margin = new Thickness(r.X, r.Y, 0, 0);
            MarqueeBox.Width = r.Width;
            MarqueeBox.Height = r.Height;
        }

        PortHintBox.IsVisible = _attached?.PortHint is not null;
        if (_attached?.PortHint is { } hint)
        {
            PortHintText.Text = hint.Text;
            PortHintBox.Margin = new Thickness(hint.Position.X + 10, hint.Position.Y - 10, 0, 0);
        }
    }

    private void UpdateViewport()
    {
        if (_attached is { } vm)
        {
            NodeHost.RenderTransform = new MatrixTransform(Matrix.CreateScale(vm.Zoom, vm.Zoom) * Matrix.CreateTranslation(vm.OffsetX, vm.OffsetY));
        }
    }
}
