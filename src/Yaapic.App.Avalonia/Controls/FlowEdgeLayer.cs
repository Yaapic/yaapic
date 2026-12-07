using System.Collections.Specialized;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Yaapic.Core.Flows.Canvas;
using Yaapic.ViewModels.Flows;

namespace Yaapic.App.Avalonia.Controls;

/// <summary>
/// Draws the dotted grid (screen space), the edges and the pending edge (canvas space) of a <see cref="FlowCanvasViewModel"/>. Plain edges
/// are batched in two geometries (static, and attached to a node being moved) because one <c>DrawGeometry</c> per edge runs at 10 fps with
/// 400 edges (spike M9-03).
/// </summary>
public sealed class FlowEdgeLayer : Control
{
    /// <summary>Identifies the <see cref="ViewModel"/> property.</summary>
    public static readonly StyledProperty<FlowCanvasViewModel?> ViewModelProperty =
        AvaloniaProperty.Register<FlowEdgeLayer, FlowCanvasViewModel?>(nameof(ViewModel));

    private const double DotMinZoom = 0.5;

    private readonly HashSet<FlowEdgeViewModel> _moving = [];
    private FlowCanvasViewModel? _attached;
    private StreamGeometry? _static;
    private StreamGeometry? _dynamic;

    static FlowEdgeLayer()
    {
        AffectsRender<FlowEdgeLayer>(ViewModelProperty);
        ViewModelProperty.Changed.AddClassHandler<FlowEdgeLayer>((layer, _) => layer.Attach(layer.ViewModel));
    }

    /// <summary>Initializes the layer.</summary>
    public FlowEdgeLayer() => ActualThemeVariantChanged += (_, _) => InvalidateVisual();

    /// <summary>Gets or sets the canvas view model whose edges are drawn.</summary>
    public FlowCanvasViewModel? ViewModel
    {
        get => GetValue(ViewModelProperty);
        set => SetValue(ViewModelProperty, value);
    }

    /// <inheritdoc />
    public override void Render(DrawingContext context)
    {
        if (_attached is not { } vm)
        {
            return;
        }

        DrawDots(context, vm);
        var muted = FlowBrushes.Find(this, "YaapicTextSecondaryBrush");
        var accent = FlowBrushes.Find(this, "YaapicAccentFillBrush");
        using (context.PushTransform(Matrix.CreateScale(vm.Zoom, vm.Zoom) * Matrix.CreateTranslation(vm.OffsetX, vm.OffsetY)))
        {
            _static ??= Build(e => !IsStyled(e) && !_moving.Contains(e));
            _dynamic ??= Build(e => !IsStyled(e) && _moving.Contains(e));
            var plain = new Pen(muted, 2);
            context.DrawGeometry(null, plain, _static);
            context.DrawGeometry(null, plain, _dynamic);
            foreach (var edge in vm.Edges.Where(IsStyled))
            {
                context.DrawGeometry(null, new Pen(accent, edge.IsSelected ? 3 : 2), Build(e => e == edge));
            }

            if (vm.PendingEdge is { } pending)
            {
                var geometry = new StreamGeometry();
                using (var g = geometry.Open())
                {
                    Figure(g, pending);
                }

                context.DrawGeometry(null, new Pen(accent, 2, new DashStyle([3, 2], 0)), geometry);
            }
        }
    }

    private static bool IsStyled(FlowEdgeViewModel edge) => edge.IsSelected || edge.IsTaken;

    private static void Figure(StreamGeometryContext g, FlowBezier c)
    {
        g.BeginFigure(new Point(c.P0.X, c.P0.Y), false);
        g.CubicBezierTo(new Point(c.P1.X, c.P1.Y), new Point(c.P2.X, c.P2.Y), new Point(c.P3.X, c.P3.Y));
        g.EndFigure(false);
    }

    private StreamGeometry Build(Func<FlowEdgeViewModel, bool> include)
    {
        var geometry = new StreamGeometry();
        using var g = geometry.Open();
        foreach (var edge in _attached!.Edges.Where(include))
        {
            Figure(g, edge.Curve);
        }

        return geometry;
    }

    // One horizontal line per grid row with a zero-length round dash every grid step, for the visible area only.
    private void DrawDots(DrawingContext context, FlowCanvasViewModel vm)
    {
        if (vm.Zoom < DotMinZoom)
        {
            return;
        }

        var step = FlowGeometry.Grid * vm.Zoom;
        var pen = new Pen(FlowBrushes.Find(this, "YaapicBorderDefaultBrush"), 2, new DashStyle([0, step / 2], 0), PenLineCap.Round);
        var x0 = (vm.OffsetX % step) - step;
        for (var y = (vm.OffsetY % step) - step; y < Bounds.Height + step; y += step)
        {
            context.DrawLine(pen, new Point(x0, y), new Point(Bounds.Width + step, y));
        }
    }

    private void Attach(FlowCanvasViewModel? vm)
    {
        if (_attached is { } old)
        {
            old.PropertyChanged -= OnCanvasChanged;
            old.Edges.CollectionChanged -= OnEdgesChanged;
            foreach (var edge in old.Edges)
            {
                edge.PropertyChanged -= OnEdgeChanged;
            }
        }

        _attached = vm;
        Reset();
        if (vm is null)
        {
            return;
        }

        vm.PropertyChanged += OnCanvasChanged;
        vm.Edges.CollectionChanged += OnEdgesChanged;
        foreach (var edge in vm.Edges)
        {
            edge.PropertyChanged += OnEdgeChanged;
        }
    }

    // shortcut: the moving set is only cleared when the edge collection changes, so edges stay in the per-move geometry after a drag
    // ends (still correct, only slower to rebuild); upgrade if the view model gains a drag-ended signal.
    private void Reset()
    {
        _moving.Clear();
        _static = _dynamic = null;
        InvalidateVisual();
    }

    private void OnCanvasChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(FlowCanvasViewModel.Zoom) or nameof(FlowCanvasViewModel.OffsetX) or nameof(FlowCanvasViewModel.OffsetY)
            or nameof(FlowCanvasViewModel.PendingEdge))
        {
            InvalidateVisual();
        }
    }

    private void OnEdgesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        foreach (var edge in e.OldItems?.Cast<FlowEdgeViewModel>() ?? [])
        {
            edge.PropertyChanged -= OnEdgeChanged;
        }

        foreach (var edge in e.NewItems?.Cast<FlowEdgeViewModel>() ?? [])
        {
            edge.PropertyChanged -= OnEdgeChanged;
            edge.PropertyChanged += OnEdgeChanged;
        }

        if (e.Action == NotifyCollectionChangedAction.Reset)
        {
            foreach (var edge in _attached!.Edges)
            {
                edge.PropertyChanged -= OnEdgeChanged;
                edge.PropertyChanged += OnEdgeChanged;
            }
        }

        Reset();
    }

    private void OnEdgeChanged(object? sender, PropertyChangedEventArgs e)
    {
        var edge = (FlowEdgeViewModel)sender!;
        switch (e.PropertyName)
        {
            case nameof(FlowEdgeViewModel.Curve):
                if (_moving.Add(edge))
                {
                    _static = null;
                }

                _dynamic = null;
                InvalidateVisual();
                break;
            case nameof(FlowEdgeViewModel.IsSelected) or nameof(FlowEdgeViewModel.IsTaken):
                _static = _dynamic = null;
                InvalidateVisual();
                break;
        }
    }
}
