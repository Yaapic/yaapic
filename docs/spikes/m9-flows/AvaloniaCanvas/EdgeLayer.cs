using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace FlowSpike;

/// <summary>Draws the dotted grid (screen space) and every edge (canvas space, the view model's zoom and offset applied here).</summary>
public sealed class EdgeLayer : Control
{
    private static readonly Pen EdgePen = new(new SolidColorBrush(Color.FromRgb(140, 140, 140)), 2);
    private static readonly IBrush DotBrush = new SolidColorBrush(Color.FromRgb(70, 70, 70));
    private readonly Dictionary<EdgeVm, StreamGeometry> _geometries = [];
    private readonly Dictionary<NodeVm, List<EdgeVm>> _edgesByNode = [];
    private CanvasVm? _vm;
    private StreamGeometry? _all;
    private StreamGeometry? _dynamic;
    private readonly HashSet<NodeVm> _moving = [];
    private static readonly bool OneGeometry = !Environment.GetCommandLineArgs().Contains("--per-edge");
    private static readonly bool NoGrid = Environment.GetCommandLineArgs().Contains("--no-grid");
    private static readonly bool NoEdges = Environment.GetCommandLineArgs().Contains("--no-edges");

    public void Attach(CanvasVm vm)
    {
        _vm = vm;
        foreach (var edge in vm.Edges)
        {
            _geometries[edge] = Build(edge);
            Index(edge.From, edge);
            Index(edge.To, edge);
        }

        foreach (var node in vm.Nodes)
        {
            node.PropertyChanged += OnNodeChanged;
        }

        vm.ViewportChanged += InvalidateVisual;
    }

    public override void Render(DrawingContext context)
    {
        if (_vm is null)
        {
            return;
        }

        // Dots: a zero-length round dash every grid step on one line per visible row.
        if (_vm.Zoom >= 0.5 && !NoGrid)
        {
            var step = CanvasVm.Grid * _vm.Zoom;
            var pen = new Pen(DotBrush, 2, new DashStyle([0, step / 2], 0), PenLineCap.Round);
            var x0 = (_vm.OffsetX % step) - step;
            for (var y = (_vm.OffsetY % step) - step; y < Bounds.Height + step; y += step)
            {
                context.DrawLine(pen, new Point(x0, y), new Point(Bounds.Width + step, y));
            }
        }

        using (context.PushTransform(Matrix.CreateScale(_vm.Zoom, _vm.Zoom) * Matrix.CreateTranslation(_vm.OffsetX, _vm.OffsetY)))
        {
            if (OneGeometry && !NoEdges)
            {
                // All edges in one geometry, rebuilt only after a node moved.
                // Static edges in one geometry (rebuilt when a node starts moving), edges of moving nodes in a second one (rebuilt each move).
                _all ??= BuildAll(e => !_moving.Contains(e.From) && !_moving.Contains(e.To));
                _dynamic ??= BuildAll(e => _moving.Contains(e.From) || _moving.Contains(e.To));
                context.DrawGeometry(null, EdgePen, _all);
                context.DrawGeometry(null, EdgePen, _dynamic);
            }
            else
            {
                foreach (var geometry in NoEdges ? Enumerable.Empty<StreamGeometry>() : _geometries.Values)
                {
                    context.DrawGeometry(null, EdgePen, geometry);
                }
            }
        }
    }

    private StreamGeometry BuildAll(Func<EdgeVm, bool> include)
    {
        var geometry = new StreamGeometry();
        using var g = geometry.Open();
        foreach (var edge in _vm!.Edges.Where(include))
        {
            var c = edge.Curve();
            g.BeginFigure(new Point(c.X0, c.Y0), false);
            g.CubicBezierTo(new Point(c.X1, c.Y1), new Point(c.X2, c.Y2), new Point(c.X3, c.Y3));
            g.EndFigure(false);
        }

        return geometry;
    }

    private static StreamGeometry Build(EdgeVm edge)
    {
        var c = edge.Curve();
        var geometry = new StreamGeometry();
        using var g = geometry.Open();
        g.BeginFigure(new Point(c.X0, c.Y0), false);
        g.CubicBezierTo(new Point(c.X1, c.Y1), new Point(c.X2, c.Y2), new Point(c.X3, c.Y3));
        g.EndFigure(false);
        return geometry;
    }

    private void Index(NodeVm node, EdgeVm edge)
    {
        if (!_edgesByNode.TryGetValue(node, out var list))
        {
            _edgesByNode[node] = list = [];
        }

        list.Add(edge);
    }

    private void OnNodeChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_edgesByNode.TryGetValue((NodeVm)sender!, out var list))
        {
            foreach (var edge in list)
            {
                _geometries[edge] = Build(edge);
            }

            if (_moving.Add((NodeVm)sender!))
            {
                _all = null;
            }

            _dynamic = null;
            InvalidateVisual();
        }
    }
}
