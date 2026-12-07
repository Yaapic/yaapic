using Yaapic.Domain.Flows;

namespace Yaapic.Core.Flows.Canvas;

/// <summary>Node sizes, port positions, edge curves and snapping of the flow canvas (ADR 0031, "Canvas geometry").</summary>
public static class FlowGeometry
{
    /// <summary>The node width.</summary>
    public const double NodeWidth = 200;

    /// <summary>The height of the node header (name and summary).</summary>
    public const double HeaderHeight = 40;

    /// <summary>The height of one output port row.</summary>
    public const double PortRowHeight = 24;

    /// <summary>The vertical offset of the input port from the node top.</summary>
    public const double InputPortY = 20;

    /// <summary>The grid step.</summary>
    public const double Grid = 20;

    /// <summary>The port hit radius, in screen pixels.</summary>
    public const double PortRadius = 8;

    /// <summary>The edge hit distance, in screen pixels.</summary>
    public const double EdgeTolerance = 6;

    /// <summary>The smallest zoom.</summary>
    public const double MinZoom = 0.25;

    /// <summary>The largest zoom.</summary>
    public const double MaxZoom = 2.0;

    /// <summary>The zoom factor of one mouse wheel notch.</summary>
    public const double WheelFactor = 1.1;

    /// <summary>The margin added around the content by "Fit".</summary>
    public const double FitMargin = 40;

    /// <summary>The smallest horizontal distance from an edge end to its control point.</summary>
    private const double MinControlDistance = 40;

    /// <summary>The largest distance from an end of a backward edge to its control point.</summary>
    private const double MaxBackwardControlDistance = 100;

    /// <summary>Gets the height of a node of a kind.</summary>
    /// <param name="kind">The kind.</param>
    /// <returns>The header plus one row per output port (at least one).</returns>
    public static double NodeHeight(FlowNodeKind kind) => HeaderHeight + PortRowHeight * Math.Max(1, FlowPorts.OutputsOf(kind).Count);

    /// <summary>Gets the bounds of a node.</summary>
    /// <param name="node">The node.</param>
    /// <returns>The bounds, in canvas units.</returns>
    public static FlowRect Bounds(FlowNode node) => new(node.X, node.Y, NodeWidth, NodeHeight(node.Kind));

    /// <summary>Gets the centre of the input port of a node.</summary>
    /// <param name="node">The node.</param>
    /// <returns>The port centre, in canvas units.</returns>
    public static FlowPoint InputPort(FlowNode node) => new(node.X, node.Y + InputPortY);

    /// <summary>Gets the centre of an output port of a node.</summary>
    /// <param name="node">The node.</param>
    /// <param name="port">The output port name.</param>
    /// <returns>The port centre, in canvas units.</returns>
    /// <exception cref="ArgumentException">The node kind has no such output port.</exception>
    public static FlowPoint OutputPort(FlowNode node, string port)
    {
        var row = IndexOf(FlowPorts.OutputsOf(node.Kind), port);
        if (row < 0)
        {
            throw new ArgumentException($"A {node.Kind} node has no output port '{port}'.", nameof(port));
        }

        return new FlowPoint(node.X + NodeWidth, node.Y + HeaderHeight + PortRowHeight / 2 + PortRowHeight * row);
    }

    /// <summary>Gets the curve of an edge from an output port to an input port.</summary>
    /// <param name="from">The output port centre.</param>
    /// <param name="to">The input port centre.</param>
    /// <returns>The curve, with horizontal control points; a backward edge loops back close to its nodes.</returns>
    public static FlowBezier Edge(FlowPoint from, FlowPoint to)
    {
        var backward = to.X < from.X + 2 * MinControlDistance;
        var d = backward
            ? Math.Clamp(Math.Abs(to.Y - from.Y) / 4, MinControlDistance, MaxBackwardControlDistance)
            : Math.Max(MinControlDistance, Math.Abs(to.X - from.X) / 2);
        return new FlowBezier(from, new FlowPoint(from.X + d, from.Y), new FlowPoint(to.X - d, to.Y), to);
    }

    /// <summary>Rounds a point to the nearest grid intersection.</summary>
    /// <param name="p">The point.</param>
    /// <returns>The snapped point.</returns>
    public static FlowPoint Snap(FlowPoint p) => new(SnapValue(p.X), SnapValue(p.Y));

    /// <summary>Gets the bounds of every node.</summary>
    /// <param name="nodes">The nodes.</param>
    /// <returns>The union of the node bounds, or <see langword="null"/> when there is no node.</returns>
    public static FlowRect? ContentBounds(IReadOnlyList<FlowNode> nodes)
    {
        FlowRect? bounds = null;
        foreach (var node in nodes)
        {
            bounds = bounds?.Union(Bounds(node)) ?? Bounds(node);
        }

        return bounds;
    }

    /// <summary>Gets the bounds of the nodes and of the drawable edges of a flow.</summary>
    /// <param name="flow">The flow.</param>
    /// <returns>The union of the node bounds and the control-point boxes of the edges, or <see langword="null"/> when there is no node.</returns>
    public static FlowRect? ContentBounds(FlowDefinition flow)
    {
        var bounds = ContentBounds(flow.Nodes);
        foreach (var edge in flow.Edges)
        {
            if (flow.FindNode(edge.From) is not { } from || flow.FindNode(edge.To) is not { } to
                || !FlowPorts.OutputsOf(from.Kind).Contains(edge.Port))
            {
                continue;
            }

            var c = Edge(OutputPort(from, edge.Port), InputPort(to));
            var left = Math.Min(Math.Min(c.P0.X, c.P1.X), Math.Min(c.P2.X, c.P3.X));
            var top = Math.Min(Math.Min(c.P0.Y, c.P1.Y), Math.Min(c.P2.Y, c.P3.Y));
            var right = Math.Max(Math.Max(c.P0.X, c.P1.X), Math.Max(c.P2.X, c.P3.X));
            var bottom = Math.Max(Math.Max(c.P0.Y, c.P1.Y), Math.Max(c.P2.Y, c.P3.Y));
            var box = new FlowRect(left, top, right - left, bottom - top);
            bounds = bounds?.Union(box) ?? box;
        }

        return bounds;
    }

    private static double SnapValue(double value) => Math.Round(value / Grid, MidpointRounding.AwayFromZero) * Grid;

    private static int IndexOf(IReadOnlyList<string> ports, string port)
    {
        for (var i = 0; i < ports.Count; i++)
        {
            if (ports[i] == port)
            {
                return i;
            }
        }

        return -1;
    }
}
