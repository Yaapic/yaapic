using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace FlowSpike;

/// <summary>Hosts the edge layer and the node ItemsControl; forwards pointer events to the view model.</summary>
public sealed partial class MainWindow : Window
{
    private readonly CanvasVm _vm = null!;
    private NodeVm? _dragged;
    private bool _panning;
    private Point _last;

    /// <summary>For the previewer.</summary>
    public MainWindow() => InitializeComponent();

    public MainWindow(CanvasVm vm) : this()
    {
        _vm = vm;
        DataContext = vm;
        Edges.Attach(vm);
        var transform = (MatrixTransform)Nodes.RenderTransform!;
        vm.ViewportChanged += () => transform.Matrix =
            Matrix.CreateScale(vm.Zoom, vm.Zoom) * Matrix.CreateTranslation(vm.OffsetX, vm.OffsetY);
        Root.PointerPressed += OnPressed;
        Root.PointerMoved += OnMoved;
        Root.PointerReleased += (_, e) =>
        {
            _dragged = null;
            _panning = false;
            e.Pointer.Capture(null);
        };
        Root.PointerWheelChanged += (_, e) =>
        {
            var p = e.GetPosition(Root);
            _vm.ZoomAt(p.X, p.Y, e.Delta.Y * 120);
            e.Handled = true;
        };
    }

    private void OnPressed(object? sender, PointerPressedEventArgs e)
    {
        var point = e.GetCurrentPoint(Root);
        if (!point.Properties.IsLeftButtonPressed && !point.Properties.IsMiddleButtonPressed)
        {
            return;
        }

        // A press inside a node template drags that node; anywhere else pans.
        _dragged = point.Properties.IsLeftButtonPressed
            ? (e.Source as Visual)?.GetSelfAndVisualAncestors().OfType<Control>().Select(c => c.DataContext).OfType<NodeVm>().FirstOrDefault()
            : null;
        _panning = _dragged is null;
        _last = point.Position;
        e.Pointer.Capture(Root);
    }

    private void OnMoved(object? sender, PointerEventArgs e)
    {
        if (_dragged is null && !_panning)
        {
            return;
        }

        var position = e.GetPosition(Root);
        var (dx, dy) = (position.X - _last.X, position.Y - _last.Y);
        _last = position;
        if (_dragged is not null)
        {
            _vm.DragNode(_dragged, dx, dy);
        }
        else
        {
            _vm.Pan(dx, dy);
        }
    }
}
