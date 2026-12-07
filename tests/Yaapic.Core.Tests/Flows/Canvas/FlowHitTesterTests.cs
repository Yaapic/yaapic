using Yaapic.Core.Flows.Canvas;
using Yaapic.Domain.Flows;

namespace Yaapic.Core.Tests.Flows.Canvas;

public class FlowHitTesterTests
{
    private static FlowDefinition Flow(IReadOnlyList<FlowNode> nodes, params FlowEdge[] edges) => new(Guid.NewGuid(), "f", [], nodes, edges);

    [Fact]
    public void Ports_win_over_their_node()
    {
        var node = FlowNode.Create(FlowNodeKind.Condition, "c", 100, 60);
        var flow = Flow([node]);

        Assert.Equal(new FlowHit(FlowHitKind.OutputPort, node.Id, FlowPorts.True, null), FlowHitTester.HitTest(flow, new(296, 112), 1));
        Assert.Equal(new FlowHit(FlowHitKind.InputPort, node.Id, FlowPorts.In, null), FlowHitTester.HitTest(flow, new(101, 80), 1));
        Assert.Equal(new FlowHit(FlowHitKind.Node, node.Id, null, null), FlowHitTester.HitTest(flow, new(150, 100), 1));
        Assert.Equal(FlowHit.None, FlowHitTester.HitTest(flow, new(0, 0), 1));
    }

    [Fact]
    public void Start_node_has_no_input_port()
    {
        var start = FlowNode.Create(FlowNodeKind.Start, "s", 0, 0);

        Assert.Equal(FlowHitKind.Node, FlowHitTester.HitTest(Flow([start]), new(1, 20), 1).Kind);
    }

    [Fact]
    public void Topmost_of_two_overlapping_nodes_wins()
    {
        var below = FlowNode.Create(FlowNodeKind.Delay, "a", 0, 0);
        var above = FlowNode.Create(FlowNodeKind.Delay, "b", 100, 20);

        Assert.Equal(above.Id, FlowHitTester.HitTest(Flow([below, above]), new(150, 40), 1).NodeId);
        Assert.Equal(below.Id, FlowHitTester.HitTest(Flow([above, below]), new(150, 40), 1).NodeId);
    }

    [Fact]
    public void Node_wins_over_an_edge()
    {
        var start = FlowNode.Create(FlowNodeKind.Start, "s", 0, 0);
        var end = FlowNode.Create(FlowNodeKind.End, "e", 600, 0);
        var middle = FlowNode.Create(FlowNodeKind.Delay, "m", 300, 0);
        var edge = new FlowEdge(Guid.NewGuid(), start.Id, FlowPorts.Out, end.Id);
        var onCurve = new FlowPoint(400, 36); // the curve at t = 0.5

        Assert.Equal(new FlowHit(FlowHitKind.Edge, null, null, edge.Id), FlowHitTester.HitTest(Flow([start, end], edge), onCurve, 1));
        Assert.Equal(middle.Id, FlowHitTester.HitTest(Flow([start, end, middle], edge), onCurve, 1).NodeId);
    }

    [Fact]
    public void Backward_edge_hits_on_the_curve_but_not_where_the_old_bulge_was()
    {
        var start = FlowNode.Create(FlowNodeKind.Start, "s", 600, 0);
        var end = FlowNode.Create(FlowNodeKind.End, "e", 0, 0);
        var edge = new FlowEdge(Guid.NewGuid(), start.Id, FlowPorts.Out, end.Id);
        var flow = Flow([start, end], edge);

        Assert.Equal(FlowHitKind.Edge, FlowHitTester.HitTest(flow, new(400, 36), 1).Kind);
        Assert.Equal(FlowHitKind.None, FlowHitTester.HitTest(flow, new(864, 50), 1).Kind);
    }

    [Theory]
    [InlineData(0.5, 8, true)]
    [InlineData(0.5, 20, false)]
    [InlineData(2, 2, true)]
    [InlineData(2, 8, false)]
    public void Edge_tolerance_is_divided_by_the_zoom(double zoom, double offset, bool hit)
    {
        var start = FlowNode.Create(FlowNodeKind.Start, "s", 0, 0);
        var end = FlowNode.Create(FlowNodeKind.End, "e", 600, 0);
        var edge = new FlowEdge(Guid.NewGuid(), start.Id, FlowPorts.Out, end.Id);

        var result = FlowHitTester.HitTest(Flow([start, end], edge), new(400, 36 + offset), zoom);

        Assert.Equal(hit ? FlowHitKind.Edge : FlowHitKind.None, result.Kind);
    }

    [Fact]
    public void Edge_on_an_unknown_port_is_ignored()
    {
        var start = FlowNode.Create(FlowNodeKind.Start, "s", 0, 0);
        var end = FlowNode.Create(FlowNodeKind.End, "e", 600, 0);
        var edge = new FlowEdge(Guid.NewGuid(), start.Id, FlowPorts.Error, end.Id);

        Assert.Equal(FlowHit.None, FlowHitTester.HitTest(Flow([start, end], edge), new(400, 36), 1));
    }
}
