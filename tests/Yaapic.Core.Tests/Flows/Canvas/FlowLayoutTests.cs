using Yaapic.Core.Flows.Canvas;
using Yaapic.Domain.Flows;

namespace Yaapic.Core.Tests.Flows.Canvas;

public class FlowLayoutTests
{
    private static FlowNode Node(FlowNodeKind kind, double x, double y) => FlowNode.Create(kind, kind.ToString(), x, y);

    private static FlowEdge Edge(FlowNode from, string port, FlowNode to) => new(Guid.NewGuid(), from.Id, port, to.Id);

    [Fact]
    public void Align_left_and_top_use_the_extreme_node()
    {
        var a = Node(FlowNodeKind.Delay, 100, 40);
        var b = Node(FlowNodeKind.Delay, 60, 200);

        var left = FlowLayout.Arrange([a, b], FlowArrangement.AlignLeft);
        var top = FlowLayout.Arrange([a, b], FlowArrangement.AlignTop);

        Assert.Equal(new FlowPoint(60, 40), left[a.Id]);
        Assert.Equal(new FlowPoint(60, 200), left[b.Id]);
        Assert.Equal(new FlowPoint(100, 40), top[a.Id]);
        Assert.Equal(new FlowPoint(60, 40), top[b.Id]);
    }

    [Fact]
    public void Distribution_keeps_the_ends_and_equalises_the_gaps()
    {
        var a = Node(FlowNodeKind.Delay, 0, 0);
        var b = Node(FlowNodeKind.Delay, 260, 20);
        var c = Node(FlowNodeKind.Delay, 800, 40);

        var h = FlowLayout.Arrange([c, a, b], FlowArrangement.DistributeHorizontally);

        Assert.Equal(new FlowPoint(0, 0), h[a.Id]);
        Assert.Equal(new FlowPoint(400, 20), h[b.Id]);
        Assert.Equal(new FlowPoint(800, 40), h[c.Id]);

        var top = Node(FlowNodeKind.Request, 0, 0);
        var mid = Node(FlowNodeKind.Delay, 0, 300);
        var bottom = Node(FlowNodeKind.Delay, 0, 400);
        var v = FlowLayout.Arrange([top, mid, bottom], FlowArrangement.DistributeVertically);

        // Span 400, heights above the last 88 + 64: gaps of 124, the middle node lands at 212 then snaps to 220.
        Assert.Equal(new FlowPoint(0, 220), v[mid.Id]);
        Assert.Equal(new FlowPoint(0, 400), v[bottom.Id]);
    }

    [Fact]
    public void Arrange_needs_enough_nodes()
    {
        var a = Node(FlowNodeKind.Delay, 0, 0);
        var b = Node(FlowNodeKind.Delay, 100, 100);

        Assert.Empty(FlowLayout.Arrange([a], FlowArrangement.AlignLeft));
        Assert.Empty(FlowLayout.Arrange([a, b], FlowArrangement.DistributeVertically));
    }

    [Fact]
    public void Tidy_lays_out_columns_by_longest_path_from_start()
    {
        var start = Node(FlowNodeKind.Start, 40, 40);
        var cond = Node(FlowNodeKind.Condition, 900, 900);
        var request = Node(FlowNodeKind.Request, 0, 500);
        var end = Node(FlowNodeKind.End, 300, 0);
        var flow = new FlowDefinition(Guid.NewGuid(), "f", [], [end, request, cond, start],
        [
            Edge(start, FlowPorts.Out, cond),
            Edge(cond, FlowPorts.False, end),
            Edge(cond, FlowPorts.True, request),
            Edge(request, FlowPorts.Out, end),
        ]);

        var p = FlowLayout.Tidy(flow);

        const double Column = FlowGeometry.NodeWidth + FlowLayout.ColumnGap;
        Assert.Equal(new FlowPoint(40, 40), p[start.Id]);
        Assert.Equal(new FlowPoint(40 + Column, 40), p[cond.Id]);
        Assert.Equal(new FlowPoint(40 + 2 * Column, 40), p[request.Id]);
        // End follows the longest path (start, condition, request), not the short false branch.
        Assert.Equal(new FlowPoint(40 + 3 * Column, 40), p[end.Id]);
    }

    [Fact]
    public void Tidy_ignores_loops_and_stacks_a_column_in_port_order()
    {
        var start = Node(FlowNodeKind.Start, 0, 0);
        var loop = Node(FlowNodeKind.ForEach, 0, 0);
        var body = Node(FlowNodeKind.Delay, 0, 0);
        var done = Node(FlowNodeKind.End, 0, 0);
        var flow = new FlowDefinition(Guid.NewGuid(), "f", [], [start, loop, done, body],
        [
            Edge(start, FlowPorts.Out, loop),
            Edge(loop, FlowPorts.Done, done),
            Edge(loop, FlowPorts.Item, body),
            Edge(body, FlowPorts.Out, loop),
        ]);

        var p = FlowLayout.Tidy(flow);

        const double Column = FlowGeometry.NodeWidth + FlowLayout.ColumnGap;
        Assert.Equal(new FlowPoint(Column, 0), p[loop.Id]);
        Assert.Equal(new FlowPoint(2 * Column, 0), p[body.Id]);
        // Below the 64-high body and the 40 gap: 104, snapped to 100.
        Assert.Equal(new FlowPoint(2 * Column, 100), p[done.Id]);
    }

    [Fact]
    public void Tidy_of_an_empty_flow_is_empty() =>
        Assert.Empty(FlowLayout.Tidy(new FlowDefinition(Guid.NewGuid(), "f", [], [], [])));

    [Fact]
    public void Rect_intersection_and_corners()
    {
        var r = FlowRect.FromCorners(new FlowPoint(100, 80), new FlowPoint(20, 10));

        Assert.Equal(new FlowRect(20, 10, 80, 70), r);
        Assert.True(r.Intersects(new FlowRect(90, 70, 50, 50)));
        Assert.False(r.Intersects(new FlowRect(101, 0, 10, 10)));
    }
}
