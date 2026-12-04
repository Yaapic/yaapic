using System.ComponentModel;
using System.Numerics;
using Microsoft.UI;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.UI;
using Path = Microsoft.UI.Xaml.Shapes.Path;

namespace FlowSpike;

/// <summary>The canvas: dotted grid (screen space), then a transformed content canvas holding edge paths and the node host.</summary>
public sealed partial class CanvasView : Grid
{
    internal static readonly SolidColorBrush CardBrush = new(Color.FromArgb(255, 43, 43, 43));
    internal static readonly SolidColorBrush BorderBrushValue = new(Color.FromArgb(255, 80, 80, 80));
    internal static readonly SolidColorBrush MutedBrush = new(Color.FromArgb(255, 140, 140, 140));
    internal static readonly SolidColorBrush AccentBrush = new(Color.FromArgb(255, 76, 194, 255));

    internal static readonly bool Comp = Environment.GetCommandLineArgs().Contains("--comp");
    internal static readonly bool Hybrid = Environment.GetCommandLineArgs().Contains("--hybrid");
    internal static readonly bool NoCommit = Environment.GetCommandLineArgs().Contains("--no-commit");
    private bool _frozen;
    private readonly DispatcherTimer _commit = new() { Interval = TimeSpan.FromMilliseconds(150) };
    internal static readonly bool NoGrid = Environment.GetCommandLineArgs().Contains("--no-grid");
    private readonly CanvasVm _vm;
    private readonly Path _grid = new() { Stroke = new SolidColorBrush(Color.FromArgb(255, 70, 70, 70)), StrokeThickness = 2 };
    private readonly CompositeTransform _transform = new();
    private readonly Dictionary<NodeVm, List<(EdgeVm Edge, PathFigure Figure, BezierSegment Segment)>> _edgesByNode = [];
    private readonly XyLayout? _layout;
    private readonly Canvas _content;
    private readonly Canvas _host = new();
    private NodeVm? _dragged;
    private bool _panning;
    private Point _last;

    public CanvasView(CanvasVm vm, char variant)
    {
        _vm = vm;
        Background = new SolidColorBrush(Color.FromArgb(255, 32, 32, 32));
        _grid.StrokeDashCap = PenLineCap.Round;
        _grid.StrokeStartLineCap = PenLineCap.Round;
        _grid.StrokeEndLineCap = PenLineCap.Round;
        var content = _content = new Canvas { RenderTransform = _transform };
        Children.Add(_grid);
        // The composition matrix (Comp, Hybrid) goes on a host above the XAML-transformed content, so the two compose in a known order.
        _host.Children.Add(content);
        Children.Add(_host);

        foreach (var edge in vm.Edges)
        {
            var segment = new BezierSegment();
            var figure = new PathFigure { Segments = { segment } };
            content.Children.Add(new Path { Stroke = MutedBrush, StrokeThickness = 2, Data = new PathGeometry { Figures = { figure } } });
            Add(edge.From, (edge, figure, segment));
            Add(edge.To, (edge, figure, segment));
            Update(edge, figure, segment);
        }

        foreach (var node in vm.Nodes)
        {
            node.PropertyChanged += OnNodeChanged;
        }

        if (variant == 'b')
        {
            _layout = new XyLayout(vm);
            content.Children.Add(new ItemsRepeater { ItemsSource = vm.Nodes, ItemTemplate = new NodeFactory(this), Layout = _layout });
        }
        else
        {
            content.Children.Add(new NodeItemsControl(this)
            {
                // Under AOT an ItemsPanelTemplate read from resources in C# comes back as a FrameworkTemplate (cast fails), so the
                // panel is set by a XAML style.
                Style = (Style)Application.Current.Resources["NodeHostStyle"],
                ItemsSource = vm.Nodes,
            });
        }

        _commit.Tick += (_, _) =>
        {
            _commit.Stop();
            _frozen = NoCommit; // --no-commit: only the first change is committed (checks the matrix order on screenshots)
            _transform.ScaleX = _transform.ScaleY = _vm.Zoom;
            _transform.TranslateX = _vm.OffsetX;
            _transform.TranslateY = _vm.OffsetY;
            ElementCompositionPreview.GetElementVisual(_host).TransformMatrix = Matrix4x4.Identity;
        };
        vm.ViewportChanged += OnViewportChanged;
        SizeChanged += (_, _) =>
        {
            Clip = new RectangleGeometry { Rect = new Rect(0, 0, ActualWidth, ActualHeight) };
            OnViewportChanged();
        };
        PointerPressed += OnPressed;
        PointerMoved += OnMoved;
        PointerReleased += (_, e) => End(e.Pointer);
        PointerCaptureLost += (_, _) => _dragged = null;
        PointerWheelChanged += (_, e) =>
        {
            var point = e.GetCurrentPoint(this);
            _vm.ZoomAt(point.Position.X, point.Position.Y, point.Properties.MouseWheelDelta);
            e.Handled = true;
        };
    }

    /// <summary>Called by a node view on press: starts dragging that node.</summary>
    internal void BeginNodeDrag(NodeVm node, PointerRoutedEventArgs e)
    {
        _dragged = node;
        _last = e.GetCurrentPoint(this).Position;
        CapturePointer(e.Pointer);
        e.Handled = true;
    }

    private void Add(NodeVm node, (EdgeVm, PathFigure, BezierSegment) entry)
    {
        if (!_edgesByNode.TryGetValue(node, out var list))
        {
            _edgesByNode[node] = list = [];
        }

        list.Add(entry);
    }

    private static void Update(EdgeVm edge, PathFigure figure, BezierSegment segment)
    {
        var c = edge.Curve();
        figure.StartPoint = new Point(c.X0, c.Y0);
        segment.Point1 = new Point(c.X1, c.Y1);
        segment.Point2 = new Point(c.X2, c.Y2);
        segment.Point3 = new Point(c.X3, c.Y3);
    }

    private void OnNodeChanged(object? sender, PropertyChangedEventArgs e)
    {
        var node = (NodeVm)sender!;
        if (_edgesByNode.TryGetValue(node, out var list))
        {
            foreach (var (edge, figure, segment) in list)
            {
                Update(edge, figure, segment);
            }
        }

        _layout?.Refresh();
    }

    private void OnViewportChanged()
    {
        if (Hybrid)
        {
            // Composition matrix while the viewport changes (cheap), committed to the XAML transform 150 ms after the last change
            // (one re-rasterisation, crisp text).
            var desired = Matrix4x4.CreateScale((float)_vm.Zoom) * Matrix4x4.CreateTranslation((float)_vm.OffsetX, (float)_vm.OffsetY, 0);
            var committed = Matrix4x4.CreateScale((float)_transform.ScaleX)
                * Matrix4x4.CreateTranslation((float)_transform.TranslateX, (float)_transform.TranslateY, 0);
            Matrix4x4.Invert(committed, out var inverse);
            ElementCompositionPreview.GetElementVisual(_host).TransformMatrix = inverse * desired;
            if (!_frozen)
            {
                _commit.Stop();
                _commit.Start();
            }
        }
        else if (Comp)
        {
            // Composition transform of the content visual: no XAML re-layout or re-rasterisation on zoom (bitmap scaling).
            ElementCompositionPreview.GetElementVisual(_host).TransformMatrix =
                Matrix4x4.CreateScale((float)_vm.Zoom) * Matrix4x4.CreateTranslation((float)_vm.OffsetX, (float)_vm.OffsetY, 0);
        }
        else
        {
            _transform.ScaleX = _transform.ScaleY = _vm.Zoom;
            _transform.TranslateX = _vm.OffsetX;
            _transform.TranslateY = _vm.OffsetY;
        }

        // Dots: one horizontal line per grid row with a zero-length round dash every grid step (one Path for the visible area).
        if (_vm.Zoom < 0.5 || NoGrid)
        {
            _grid.Visibility = Visibility.Collapsed;
            return;
        }

        _grid.Visibility = Visibility.Visible;
        var step = CanvasVm.Grid * _vm.Zoom;
        _grid.StrokeDashArray = [0, step / _grid.StrokeThickness];
        var x0 = (_vm.OffsetX % step) - step;
        var group = new GeometryGroup();
        for (var y = (_vm.OffsetY % step) - step; y < ActualHeight + step; y += step)
        {
            group.Children.Add(new LineGeometry { StartPoint = new Point(x0, y), EndPoint = new Point(ActualWidth + step, y) });
        }

        _grid.Data = group;
    }

    private void OnPressed(object sender, PointerRoutedEventArgs e)
    {
        var props = e.GetCurrentPoint(this).Properties;
        if (props.IsLeftButtonPressed || props.IsMiddleButtonPressed)
        {
            _panning = true;
            _last = e.GetCurrentPoint(this).Position;
            CapturePointer(e.Pointer);
        }
    }

    private void OnMoved(object sender, PointerRoutedEventArgs e)
    {
        if (_dragged is null && !_panning)
        {
            return;
        }

        var position = e.GetCurrentPoint(this).Position;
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

    private void End(Pointer pointer)
    {
        _dragged = null;
        _panning = false;
        ReleasePointerCapture(pointer);
    }
}

/// <summary>A node: rounded card with two text lines and three port dots; a Canvas so the dots on the edges are not clipped.</summary>
public sealed partial class NodeView : Canvas
{
    private readonly TextBlock _title = new() { FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly TextBlock _summary = new() { Foreground = CanvasView.MutedBrush, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly bool _positionSelf;
    private NodeVm? _node;

    public NodeView(CanvasView owner, bool positionSelf)
    {
        _positionSelf = positionSelf;
        Width = NodeVm.Width;
        Height = NodeVm.Height;
        Children.Add(new Border
        {
            Width = NodeVm.Width,
            Height = NodeVm.Height,
            CornerRadius = new CornerRadius(8),
            Background = CanvasView.CardBrush,
            BorderBrush = CanvasView.BorderBrushValue,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(12, 8, 12, 8),
            Child = new StackPanel { Children = { _title, _summary } },
        });
        foreach (var (x, y) in NodeVm.Ports)
        {
            var dot = new Ellipse { Width = 10, Height = 10, Fill = CanvasView.AccentBrush };
            SetLeft(dot, x - 5);
            SetTop(dot, y - 5);
            Children.Add(dot);
        }

        PointerPressed += (_, e) =>
        {
            if (_node is not null && e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            {
                owner.BeginNodeDrag(_node, e);
            }
        };
    }

    public void Bind(NodeVm node)
    {
        _node = node;
        _title.Text = node.Title;
        _summary.Text = node.Summary;
        AutomationProperties.SetName(this, "request: " + node.Title);
        if (_positionSelf)
        {
            node.PropertyChanged += OnChanged;
            Place();
        }
    }

    public void Unbind()
    {
        if (_node is not null && _positionSelf)
        {
            _node.PropertyChanged -= OnChanged;
        }

        _node = null;
    }

    private void OnChanged(object? sender, PropertyChangedEventArgs e) => Place();

    private void Place()
    {
        SetLeft(this, _node!.X);
        SetTop(this, _node.Y);
    }
}

/// <summary>Variant (a): an ItemsControl on a Canvas panel whose containers are node views placed from code-behind.</summary>
public sealed partial class NodeItemsControl(CanvasView owner) : ItemsControl
{
    protected override DependencyObject GetContainerForItemOverride() => new NodeView(owner, positionSelf: true);

    protected override bool IsItemItsOwnContainerOverride(object item) => item is NodeView;

    protected override void PrepareContainerForItemOverride(DependencyObject element, object item) => ((NodeView)element).Bind((NodeVm)item);

    protected override void ClearContainerForItemOverride(DependencyObject element, object item) => ((NodeView)element).Unbind();
}

/// <summary>Variant (b): element factory of the ItemsRepeater.</summary>
public sealed partial class NodeFactory(CanvasView owner) : IElementFactory
{
    public UIElement GetElement(ElementFactoryGetArgs args)
    {
        var view = new NodeView(owner, positionSelf: false);
        view.Bind((NodeVm)args.Data);
        return view;
    }

    public void RecycleElement(ElementFactoryRecycleArgs args) => ((NodeView)args.Element).Unbind();
}

/// <summary>Variant (b): arranges every item at its node's X/Y (no virtualisation: the canvas has no scroll viewer).</summary>
public sealed partial class XyLayout(CanvasVm vm) : VirtualizingLayout
{
    public void Refresh() => InvalidateArrange();

    protected override Size MeasureOverride(VirtualizingLayoutContext context, Size availableSize)
    {
        var size = new Size(NodeVm.Width, NodeVm.Height);
        double right = 0, bottom = 0;
        for (var i = 0; i < context.ItemCount; i++)
        {
            context.GetOrCreateElementAt(i).Measure(size);
            right = Math.Max(right, vm.Nodes[i].X + NodeVm.Width);
            bottom = Math.Max(bottom, vm.Nodes[i].Y + NodeVm.Height);
        }

        return new Size(right, bottom);
    }

    protected override Size ArrangeOverride(VirtualizingLayoutContext context, Size finalSize)
    {
        for (var i = 0; i < context.ItemCount; i++)
        {
            var node = vm.Nodes[i];
            context.GetOrCreateElementAt(i).Arrange(new Rect(node.X, node.Y, NodeVm.Width, NodeVm.Height));
        }

        return finalSize;
    }
}
