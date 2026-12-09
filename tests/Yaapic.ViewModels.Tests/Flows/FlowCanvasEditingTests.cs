using Yaapic.Core.Flows;
using Yaapic.Core.Flows.Canvas;
using Yaapic.Domain.Flows;
using Yaapic.ViewModels.Flows;

namespace Yaapic.ViewModels.Tests.Flows;

// F-17 (connect feedback, edge re-targeting, port hints), F-18 (rectangle selection) and F-20 (align and tidy) of the flows UX audit.
public sealed class FlowCanvasEditingTests
{
    private readonly FlowNode _start = FlowNode.Create(FlowNodeKind.Start, "Start", 0, 0);
    private readonly FlowNode _call = FlowNode.Create(FlowNodeKind.Request, "Call", 400, 0);
    private readonly FlowNode _end = FlowNode.Create(FlowNodeKind.End, "End", 800, 0);
    private readonly FlowNode _other = FlowNode.Create(FlowNodeKind.End, "Other", 400, 300);
    private readonly FlowEdge _callToEnd;
    private readonly FlowCanvasViewModel _vm = new(new TreeFlowRequestResolver([]));

    public FlowCanvasEditingTests()
    {
        _callToEnd = new FlowEdge(Guid.NewGuid(), _call.Id, FlowPorts.Out, _end.Id);
        _vm.Load(new FlowDefinition(
            Guid.NewGuid(), "flow", [], [_start, _call, _end, _other],
            [new FlowEdge(Guid.NewGuid(), _start.Id, FlowPorts.Out, _call.Id), _callToEnd]));
        _vm.SetViewportSize(1000, 600);
    }

    private FlowPoint Screen(FlowPoint canvas) => new FlowViewport(_vm.Zoom, _vm.OffsetX, _vm.OffsetY).ToScreen(canvas);

    private void Drag(FlowPoint from, FlowPoint to, FlowModifiers modifiers = FlowModifiers.None)
    {
        var (a, b) = (Screen(from), Screen(to));
        _vm.PointerPressed(a.X, a.Y, FlowPointerButton.Left, modifiers);
        _vm.PointerMoved((a.X + b.X) / 2, (a.Y + b.Y) / 2);
        _vm.PointerReleased(b.X, b.Y);
    }

    private FlowNodeViewModel NodeVm(FlowNode node) => _vm.Nodes.Single(n => n.Id == node.Id);

    [Fact]
    public void Shift_drag_on_the_background_selects_the_nodes_the_rectangle_touches()
    {
        var a = Screen(new FlowPoint(-50, -50));
        var b = Screen(new FlowPoint(450, 30));
        _vm.PointerPressed(a.X, a.Y, FlowPointerButton.Left, FlowModifiers.Shift);
        _vm.PointerMoved(b.X, b.Y);

        Assert.NotNull(_vm.Marquee);
        Assert.Equal([_start.Id, _call.Id], _vm.SelectedNodeIds);

        _vm.PointerReleased(b.X, b.Y);
        Assert.Null(_vm.Marquee);
        Assert.Equal([_start.Id, _call.Id], _vm.SelectedNodeIds);
    }

    [Fact]
    public void Ctrl_drag_adds_to_the_selection_and_a_plain_drag_still_pans()
    {
        var end = Screen(new FlowPoint(900, 30));
        _vm.PointerPressed(end.X, end.Y, FlowPointerButton.Left, FlowModifiers.None);
        _vm.PointerReleased(end.X, end.Y);
        Drag(new FlowPoint(350, 280), new FlowPoint(450, 320), FlowModifiers.Control);
        Assert.Equal([_end.Id, _other.Id], _vm.SelectedNodeIds);

        var offset = _vm.OffsetX;
        Drag(new FlowPoint(300, 200), new FlowPoint(340, 200));
        Assert.NotEqual(offset, _vm.OffsetX);
        Assert.Null(_vm.Marquee);
        Assert.Equal(2, _vm.Definition.Edges.Count);
    }

    [Fact]
    public void While_connecting_valid_targets_are_highlighted_and_the_others_dimmed()
    {
        var port = Screen(FlowGeometry.OutputPort(_call, FlowPorts.Error));
        _vm.PointerPressed(port.X, port.Y, FlowPointerButton.Left, FlowModifiers.None);

        Assert.Equal(FlowConnectHint.None, NodeVm(_call).ConnectHint);
        Assert.Equal(FlowConnectHint.Dimmed, NodeVm(_start).ConnectHint);
        Assert.Equal(FlowConnectHint.Target, NodeVm(_end).ConnectHint);
        Assert.Equal(FlowConnectHint.Target, NodeVm(_other).ConnectHint);

        var other = Screen(new FlowPoint(_other.X + 100, _other.Y + 30));
        _vm.PointerReleased(other.X, other.Y);
        Assert.All(_vm.Nodes, n => Assert.Equal(FlowConnectHint.None, n.ConnectHint));
        Assert.Contains(_vm.Definition.Edges, e => e.From == _call.Id && e.Port == FlowPorts.Error && e.To == _other.Id);
    }

    [Fact]
    public void Dragging_the_end_of_the_selected_edge_re_targets_it_in_one_undo_step()
    {
        var mid = Screen(_vm.Edges.Single(e => e.Id == _callToEnd.Id).Curve.At(0.5));
        _vm.PointerPressed(mid.X, mid.Y, FlowPointerButton.Left, FlowModifiers.None);
        _vm.PointerReleased(mid.X, mid.Y);
        Assert.Equal(_callToEnd.Id, _vm.SelectedEdge?.Id);

        Drag(FlowGeometry.InputPort(_end), new FlowPoint(_other.X + 100, _other.Y + 30));

        var edge = _vm.Definition.Edges.Single(e => e.Id == _callToEnd.Id);
        Assert.Equal(_other.Id, edge.To);
        Assert.Equal(2, _vm.Definition.Edges.Count);
        Assert.Equal(_callToEnd.Id, _vm.SelectedEdge?.Id);

        _vm.UndoCommand.Execute(null);
        Assert.Equal(_end.Id, _vm.Definition.Edges.Single(e => e.Id == _callToEnd.Id).To);
    }

    [Fact]
    public void Re_targeting_onto_empty_canvas_keeps_the_edge()
    {
        var mid = Screen(_vm.Edges.Single(e => e.Id == _callToEnd.Id).Curve.At(0.5));
        _vm.PointerPressed(mid.X, mid.Y, FlowPointerButton.Left, FlowModifiers.None);
        _vm.PointerReleased(mid.X, mid.Y);
        var dropped = false;
        _vm.ConnectionDropped += (_, _) => dropped = true;

        Drag(FlowGeometry.InputPort(_end), new FlowPoint(700, 500));

        Assert.False(dropped);
        Assert.Equal(_end.Id, _vm.Definition.Edges.Single(e => e.Id == _callToEnd.Id).To);
        Assert.Equal(FlowGeometry.InputPort(_end), _vm.Edges.Single(e => e.Id == _callToEnd.Id).Curve.P3);
        Assert.False(_vm.UndoCommand.CanExecute(null));
    }

    [Fact]
    public void Hovering_a_lone_out_port_shows_its_label()
    {
        var port = Screen(FlowGeometry.OutputPort(_start, FlowPorts.Out));
        _vm.PointerMoved(port.X, port.Y);
        Assert.Equal(FlowTexts.PortLabel(FlowPorts.Out), _vm.PortHint?.Text);

        // A request node already labels its ports.
        var labelled = Screen(FlowGeometry.OutputPort(_call, FlowPorts.Out));
        _vm.PointerMoved(labelled.X, labelled.Y);
        Assert.Null(_vm.PortHint);

        _vm.PointerMoved(port.X, port.Y);
        _vm.PointerExited();
        Assert.Null(_vm.PortHint);
    }

    [Fact]
    public void Align_and_tidy_move_nodes_in_one_undo_step()
    {
        _vm.KeyDown(FlowKey.A, FlowModifiers.Control);
        Assert.True(_vm.CanArrange(FlowArrangement.DistributeVertically));
        Assert.True(_vm.Arrange(FlowArrangement.AlignTop));
        Assert.All(_vm.Definition.Nodes, n => Assert.Equal(0, n.Y));

        _vm.UndoCommand.Execute(null);
        Assert.Equal(300, _vm.Definition.FindNode(_other.Id)!.Y);

        Assert.True(_vm.Tidy());
        var column = FlowGeometry.NodeWidth + FlowLayout.ColumnGap;
        Assert.Equal(new FlowPoint(column, 0), Position(_call));
        Assert.Equal(new FlowPoint(2 * column, 0), Position(_end));
        Assert.False(_vm.Tidy());

        _vm.UndoCommand.Execute(null);
        Assert.Equal(new FlowPoint(400, 0), Position(_call));
    }

    [Fact]
    public void Arrange_needs_a_selection()
    {
        Assert.False(_vm.CanArrange(FlowArrangement.AlignLeft));
        Assert.False(_vm.Arrange(FlowArrangement.AlignLeft));
        _vm.Select(_call.Id);
        Assert.False(_vm.CanArrange(FlowArrangement.AlignLeft));
    }

    private FlowPoint Position(FlowNode node) => _vm.Definition.FindNode(node.Id) is { } n ? new FlowPoint(n.X, n.Y) : default;
}
