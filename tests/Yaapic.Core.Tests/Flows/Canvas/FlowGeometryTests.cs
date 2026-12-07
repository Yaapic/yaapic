using Yaapic.Core.Flows.Canvas;
using Yaapic.Domain.Flows;

namespace Yaapic.Core.Tests.Flows.Canvas;

public class FlowGeometryTests
{
    [Theory]
    [InlineData(FlowNodeKind.Start, 64)]
    [InlineData(FlowNodeKind.End, 64)]
    [InlineData(FlowNodeKind.Delay, 64)]
    [InlineData(FlowNodeKind.SetVariable, 64)]
    [InlineData(FlowNodeKind.Request, 88)]
    [InlineData(FlowNodeKind.Script, 88)]
    [InlineData(FlowNodeKind.Condition, 88)]
    [InlineData(FlowNodeKind.ForEach, 88)]
    [InlineData(FlowNodeKind.Assert, 88)]
    public void Node_height_depends_on_the_output_count(FlowNodeKind kind, double height) =>
        Assert.Equal(height, FlowGeometry.NodeHeight(kind));

    [Fact]
    public void Ports_of_a_condition_node()
    {
        var node = FlowNode.Create(FlowNodeKind.Condition, "c", 100, 60);

        Assert.Equal(new FlowRect(100, 60, 200, 88), FlowGeometry.Bounds(node));
        Assert.Equal(new FlowPoint(100, 80), FlowGeometry.InputPort(node));
        Assert.Equal(new FlowPoint(300, 112), FlowGeometry.OutputPort(node, FlowPorts.True));
        Assert.Equal(new FlowPoint(300, 136), FlowGeometry.OutputPort(node, FlowPorts.False));
        Assert.Throws<ArgumentException>(() => FlowGeometry.OutputPort(node, FlowPorts.Out));
    }

    [Fact]
    public void Forward_edge_control_points_use_half_the_distance()
    {
        var curve = FlowGeometry.Edge(new FlowPoint(300, 112), new FlowPoint(500, 80));

        Assert.Equal(new FlowBezier(new(300, 112), new(400, 112), new(400, 80), new(500, 80)), curve);
    }

    [Fact]
    public void Backward_edge_control_points_use_at_least_40()
    {
        var curve = FlowGeometry.Edge(new FlowPoint(300, 112), new FlowPoint(260, 200));

        Assert.Equal(new FlowBezier(new(300, 112), new(340, 112), new(220, 200), new(260, 200)), curve);
    }

    [Theory]
    [InlineData(0, 40)]
    [InlineData(600, 100)]
    public void Far_backward_edge_stays_near_its_ends(double dy, double d)
    {
        var curve = FlowGeometry.Edge(new FlowPoint(800, 0), new FlowPoint(0, dy));

        Assert.Equal(800 + d, curve.P1.X);
        Assert.Equal(-d, curve.P2.X);
    }

    [Fact]
    public void Flow_content_bounds_include_backward_edges_and_skip_missing_nodes()
    {
        var a = FlowNode.Create(FlowNodeKind.Delay, "a", 600, 0);
        var b = FlowNode.Create(FlowNodeKind.Delay, "b", 0, 0);
        var flow = new FlowDefinition(Guid.NewGuid(), "f", [], [a, b], [new FlowEdge(Guid.NewGuid(), a.Id, FlowPorts.Out, b.Id)]);
        var nodesOnly = flow with { Edges = [new FlowEdge(Guid.NewGuid(), Guid.NewGuid(), FlowPorts.Out, b.Id)] };

        Assert.Equal(new FlowRect(-40, 0, 880, 64), FlowGeometry.ContentBounds(flow));
        Assert.Equal(FlowGeometry.ContentBounds(flow.Nodes), FlowGeometry.ContentBounds(nodesOnly));
    }

    [Fact]
    public void Bezier_ends_and_distance()
    {
        var curve = new FlowBezier(new(0, 0), new(10, 0), new(20, 0), new(30, 0));

        Assert.Equal(new FlowPoint(0, 0), curve.At(0));
        Assert.Equal(new FlowPoint(30, 0), curve.At(1));
        Assert.Equal(5, curve.DistanceTo(new FlowPoint(15, 5)), 9);
        Assert.Equal(5, curve.DistanceTo(new FlowPoint(35, 0)), 9);
    }

    [Theory]
    [InlineData(29, 31, 20, 40)]
    [InlineData(-11, 9, -20, 0)]
    public void Snap_rounds_to_the_grid(double x, double y, double expectedX, double expectedY) =>
        Assert.Equal(new FlowPoint(expectedX, expectedY), FlowGeometry.Snap(new FlowPoint(x, y)));

    [Fact]
    public void Content_bounds_is_the_union_of_the_nodes_or_null()
    {
        Assert.Null(FlowGeometry.ContentBounds([]));
        var bounds = FlowGeometry.ContentBounds(
            [FlowNode.Create(FlowNodeKind.Start, "s", 40, 120), FlowNode.Create(FlowNodeKind.Request, "r", 400, -20)]);
        Assert.Equal(new FlowRect(40, -20, 560, 204), bounds);
    }

    [Fact]
    public void Rect_contains_and_inflate()
    {
        var rect = new FlowRect(0, 0, 10, 10);

        Assert.True(rect.Contains(new FlowPoint(10, 10)));
        Assert.False(rect.Contains(new FlowPoint(10.1, 5)));
        Assert.Equal(new FlowRect(-2, -2, 14, 14), rect.Inflate(2));
    }
}
