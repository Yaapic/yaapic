using Yaapic.Domain.Flows;

namespace Yaapic.Core.Flows.Canvas;

/// <summary>Finds what a canvas point hits (ADR 0031, "Canvas geometry").</summary>
public static class FlowHitTester
{
    /// <summary>Hit-tests a canvas point: output port, then input port, then node (topmost first), then the closest edge.</summary>
    /// <param name="flow">The flow.</param>
    /// <param name="canvasPoint">The point, in canvas units.</param>
    /// <param name="zoom">The current zoom; the screen tolerances are divided by it.</param>
    /// <returns>The hit, or <see cref="FlowHit.None"/>.</returns>
    public static FlowHit HitTest(FlowDefinition flow, FlowPoint canvasPoint, double zoom)
    {
        var portRadius = FlowGeometry.PortRadius / zoom;
        var nodes = flow.Nodes;

        for (var i = nodes.Count - 1; i >= 0; i--)
        {
            foreach (var port in FlowPorts.OutputsOf(nodes[i].Kind))
            {
                if (Distance(canvasPoint, FlowGeometry.OutputPort(nodes[i], port)) <= portRadius)
                {
                    return new FlowHit(FlowHitKind.OutputPort, nodes[i].Id, port, null);
                }
            }
        }

        for (var i = nodes.Count - 1; i >= 0; i--)
        {
            if (FlowPorts.HasInput(nodes[i].Kind) && Distance(canvasPoint, FlowGeometry.InputPort(nodes[i])) <= portRadius)
            {
                return new FlowHit(FlowHitKind.InputPort, nodes[i].Id, FlowPorts.In, null);
            }
        }

        for (var i = nodes.Count - 1; i >= 0; i--)
        {
            if (FlowGeometry.Bounds(nodes[i]).Contains(canvasPoint))
            {
                return new FlowHit(FlowHitKind.Node, nodes[i].Id, null, null);
            }
        }

        var edgeTolerance = FlowGeometry.EdgeTolerance / zoom;
        FlowEdge? closest = null;
        var closestDistance = double.MaxValue;
        foreach (var edge in flow.Edges)
        {
            var from = flow.FindNode(edge.From);
            var to = flow.FindNode(edge.To);
            // An edge on a missing node or an unknown port is a validation issue, not drawn and not hit.
            if (from is null || to is null || !FlowPorts.OutputsOf(from.Kind).Contains(edge.Port))
            {
                continue;
            }

            var distance = FlowGeometry.Edge(FlowGeometry.OutputPort(from, edge.Port), FlowGeometry.InputPort(to)).DistanceTo(canvasPoint);
            if (distance <= edgeTolerance && distance < closestDistance)
            {
                closest = edge;
                closestDistance = distance;
            }
        }

        return closest is null ? FlowHit.None : new FlowHit(FlowHitKind.Edge, null, null, closest.Id);
    }

    private static double Distance(FlowPoint a, FlowPoint b) => Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2));
}
