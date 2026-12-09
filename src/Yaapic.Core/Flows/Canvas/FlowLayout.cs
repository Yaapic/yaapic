using Yaapic.Domain.Flows;

namespace Yaapic.Core.Flows.Canvas;

/// <summary>How <see cref="FlowLayout.Arrange"/> lines up a group of nodes.</summary>
public enum FlowArrangement
{
    /// <summary>Every node takes the left edge of the leftmost one.</summary>
    AlignLeft,

    /// <summary>Every node takes the top edge of the topmost one.</summary>
    AlignTop,

    /// <summary>The leftmost and rightmost nodes stay; the others are spread so the horizontal gaps are equal.</summary>
    DistributeHorizontally,

    /// <summary>The topmost and bottommost nodes stay; the others are spread so the vertical gaps are equal.</summary>
    DistributeVertically,
}

/// <summary>Alignment helpers and the one-shot layered layout ("Tidy") of the flow canvas (ADR 0031, "Align and tidy").</summary>
public static class FlowLayout
{
    /// <summary>The horizontal space between two columns of <see cref="Tidy"/>.</summary>
    public const double ColumnGap = 4 * FlowGeometry.Grid;

    /// <summary>The vertical space between two nodes of a column of <see cref="Tidy"/>.</summary>
    public const double RowGap = 2 * FlowGeometry.Grid;

    /// <summary>Computes the positions that line up a group of nodes; every position is snapped to the grid.</summary>
    /// <param name="nodes">The nodes to arrange.</param>
    /// <param name="arrangement">How to line them up.</param>
    /// <returns>The new top-left corner of each node, by id; empty for fewer than two nodes (three for a distribution).</returns>
    public static IReadOnlyDictionary<Guid, FlowPoint> Arrange(IReadOnlyList<FlowNode> nodes, FlowArrangement arrangement)
    {
        ArgumentNullException.ThrowIfNull(nodes);
        var result = new Dictionary<Guid, FlowPoint>();
        if (nodes.Count < 2)
        {
            return result;
        }

        switch (arrangement)
        {
            case FlowArrangement.AlignLeft:
                var left = nodes.Min(n => n.X);
                foreach (var n in nodes)
                {
                    result[n.Id] = FlowGeometry.Snap(new FlowPoint(left, n.Y));
                }

                break;
            case FlowArrangement.AlignTop:
                var top = nodes.Min(n => n.Y);
                foreach (var n in nodes)
                {
                    result[n.Id] = FlowGeometry.Snap(new FlowPoint(n.X, top));
                }

                break;
            case FlowArrangement.DistributeHorizontally when nodes.Count > 2:
                var byX = nodes.OrderBy(n => n.X).ThenBy(n => n.Y).ToList();
                var gapX = (byX[^1].X - byX[0].X - FlowGeometry.NodeWidth * (byX.Count - 1)) / (byX.Count - 1);
                var x = byX[0].X;
                foreach (var n in byX)
                {
                    result[n.Id] = FlowGeometry.Snap(new FlowPoint(x, n.Y));
                    x += FlowGeometry.NodeWidth + gapX;
                }

                break;
            case FlowArrangement.DistributeVertically when nodes.Count > 2:
                var byY = nodes.OrderBy(n => n.Y).ThenBy(n => n.X).ToList();
                var heights = byY.Sum(n => FlowGeometry.NodeHeight(n.Kind)) - FlowGeometry.NodeHeight(byY[^1].Kind);
                var gapY = (byY[^1].Y - byY[0].Y - heights) / (byY.Count - 1);
                var y = byY[0].Y;
                foreach (var n in byY)
                {
                    result[n.Id] = FlowGeometry.Snap(new FlowPoint(n.X, y));
                    y += FlowGeometry.NodeHeight(n.Kind) + gapY;
                }

                break;
        }

        return result;
    }

    /// <summary>
    /// Computes a layered layout, left to right: <c>start</c> (then every node without an incoming edge) in the first column, every other
    /// node one column after the furthest node that leads to it, loops (edges back to a node on the current path) ignored. A column lists
    /// its nodes top down in depth-first order, output ports in display order. The layout keeps the start node where it is.
    /// </summary>
    /// <param name="flow">The flow.</param>
    /// <returns>The new top-left corner of every node, by id, snapped to the grid; empty for a flow without nodes.</returns>
    public static IReadOnlyDictionary<Guid, FlowPoint> Tidy(FlowDefinition flow)
    {
        ArgumentNullException.ThrowIfNull(flow);
        var result = new Dictionary<Guid, FlowPoint>();
        if (flow.Nodes.Count == 0)
        {
            return result;
        }

        var nodes = flow.Nodes.ToDictionary(n => n.Id);
        // Drawable edges only, ordered by the output port's display row.
        var next = flow.Edges
            .Where(e => nodes.ContainsKey(e.To) && nodes.TryGetValue(e.From, out var f) && FlowPorts.OutputsOf(f.Kind).Contains(e.Port))
            .OrderBy(e => IndexOf(FlowPorts.OutputsOf(nodes[e.From].Kind), e.Port))
            .ToLookup(e => e.From, e => e.To);
        var hasInput = flow.Edges.Select(e => e.To).ToHashSet();
        var roots = flow.Nodes.Where(n => n.Kind == FlowNodeKind.Start)
            .Concat(flow.Nodes.Where(n => n.Kind != FlowNodeKind.Start && !hasInput.Contains(n.Id)))
            .Concat(flow.Nodes);

        var preorder = new Dictionary<Guid, int>();
        var postorder = new List<Guid>();
        var onPath = new HashSet<Guid>();
        var forward = new List<(Guid From, Guid To)>();
        foreach (var root in roots)
        {
            if (!preorder.ContainsKey(root.Id))
            {
                Visit(root.Id);
            }
        }

        var depth = flow.Nodes.ToDictionary(n => n.Id, _ => 0);
        var incoming = forward.ToLookup(e => e.To, e => e.From);
        // Reverse postorder is a topological order of the graph without its loops.
        for (var i = postorder.Count - 1; i >= 0; i--)
        {
            var id = postorder[i];
            foreach (var from in incoming[id])
            {
                depth[id] = Math.Max(depth[id], depth[from] + 1);
            }
        }

        var start = flow.Nodes.FirstOrDefault(n => n.Kind == FlowNodeKind.Start) ?? flow.Nodes[0];
        foreach (var column in flow.Nodes.GroupBy(n => depth[n.Id]))
        {
            var x = start.X + column.Key * (FlowGeometry.NodeWidth + ColumnGap);
            var y = start.Y;
            foreach (var n in column.OrderBy(n => preorder[n.Id]))
            {
                result[n.Id] = FlowGeometry.Snap(new FlowPoint(x, y));
                y += FlowGeometry.NodeHeight(n.Kind) + RowGap;
            }
        }

        return result;

        void Visit(Guid id)
        {
            preorder[id] = preorder.Count;
            onPath.Add(id);
            foreach (var to in next[id])
            {
                if (!preorder.ContainsKey(to))
                {
                    forward.Add((id, to));
                    Visit(to);
                }
                else if (!onPath.Contains(to))
                {
                    forward.Add((id, to));
                }
            }

            onPath.Remove(id);
            postorder.Add(id);
        }
    }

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
