using Yaapic.Core.Flows;
using Yaapic.Core.Flows.Canvas;
using Yaapic.Core.Storage;
using Yaapic.Domain.Collections;
using Yaapic.Domain.Flows;
using Yaapic.Domain.Http;
using Yaapic.Localization;
using Yaapic.TestDoubles;
using Yaapic.ViewModels.Console;
using Yaapic.ViewModels.Flows;

namespace Yaapic.ViewModels.Tests.Flows;

// F-08 (drop a connection on empty space) and F-09 (copy, cut, paste) of the flows UX audit.
public sealed class FlowCopyPasteDropTests
{
    private const FlowModifiers Ctrl = FlowModifiers.Control;

    private readonly InMemoryFlowStore _store = new();
    private readonly ConsoleViewModel _console = new();
    private readonly HttpRequestDefinition _request = HttpRequestDefinition.Create("get") with { Url = "http://h/a" };
    private readonly FlowNode _start = FlowNode.Create(FlowNodeKind.Start, "Start", 0, 0);
    private readonly FlowNode _end = FlowNode.Create(FlowNodeKind.End, "End", 800, 0);
    private readonly FlowNode _call;

    public FlowCopyPasteDropTests() =>
        _call = FlowNode.Create(FlowNodeKind.Request, "Call", 400, 0) with { RequestId = _request.Id };

    private async Task<FlowsViewModel> LoadedAsync()
    {
        var flow = new FlowDefinition(
            Guid.NewGuid(), "flow", [], [_start, _call, _end],
            [new FlowEdge(Guid.NewGuid(), _start.Id, FlowPorts.Out, _call.Id), new FlowEdge(Guid.NewGuid(), _call.Id, FlowPorts.Out, _end.Id)]);
        await _store.SaveAsync(flow, TestContext.Current.CancellationToken);
        var vm = FlowsRig.Create(_store, new FakeDialogService(), _console);
        vm.SetTree([CollectionNode.ForRequest(_request)]);
        await vm.EnsureLoadedAsync();
        vm.Canvas.SetViewportSize(800, 600);
        return vm;
    }

    private static FlowPoint ToScreen(FlowCanvasViewModel canvas, FlowPoint p) =>
        new FlowViewport(canvas.Zoom, canvas.OffsetX, canvas.OffsetY).ToScreen(p);

    [Fact]
    public async Task Copy_and_paste_clones_the_nodes_and_the_edges_between_them_never_the_start()
    {
        var canvas = (await LoadedAsync()).Canvas;
        canvas.KeyDown(FlowKey.A, Ctrl);

        Assert.True(canvas.KeyDown(FlowKey.C, Ctrl));
        Assert.True(canvas.KeyDown(FlowKey.V, Ctrl));

        var flow = canvas.Definition;
        Assert.Equal(5, flow.Nodes.Count);
        Assert.Single(flow.Nodes, n => n.Kind == FlowNodeKind.Start);
        Assert.Equal(3, flow.Edges.Count);
        var pasted = canvas.SelectedNodeIds;
        Assert.Equal(2, pasted.Count);
        Assert.DoesNotContain(_call.Id, pasted);
        Assert.Contains(flow.Edges, e => pasted.Contains(e.From) && pasted.Contains(e.To));
        Assert.Equal(_call.X + 2 * FlowGeometry.Grid, flow.FindNode(pasted[0])!.X);

        canvas.UndoCommand.Execute(null);
        Assert.Equal(3, canvas.Definition.Nodes.Count);
        Assert.Equal(2, canvas.Definition.Edges.Count);
    }

    [Fact]
    public async Task Pasting_twice_offsets_each_paste_further()
    {
        var canvas = (await LoadedAsync()).Canvas;
        canvas.KeyDown(FlowKey.A, Ctrl);
        canvas.KeyDown(FlowKey.C, Ctrl);
        canvas.KeyDown(FlowKey.V, Ctrl);
        var first = canvas.Definition.FindNode(canvas.SelectedNodeIds[0])!;
        canvas.KeyDown(FlowKey.V, Ctrl);
        var second = canvas.Definition.FindNode(canvas.SelectedNodeIds[0])!;

        Assert.Equal(first.X + 2 * FlowGeometry.Grid, second.X);
    }

    [Fact]
    public async Task Cut_removes_the_nodes_in_one_step_and_paste_brings_them_back()
    {
        var canvas = (await LoadedAsync()).Canvas;
        canvas.KeyDown(FlowKey.A, Ctrl);

        Assert.True(canvas.KeyDown(FlowKey.X, Ctrl));
        Assert.Equal([_start.Id], canvas.Definition.Nodes.Select(n => n.Id));
        Assert.True(canvas.KeyDown(FlowKey.V, Ctrl));
        Assert.Equal(3, canvas.Definition.Nodes.Count);

        canvas.UndoCommand.Execute(null);
        canvas.UndoCommand.Execute(null);
        Assert.Equal(3, canvas.Definition.Nodes.Count);
        Assert.Contains(_call.Id, canvas.Definition.Nodes.Select(n => n.Id));
    }

    [Fact]
    public async Task The_start_node_is_never_copied_and_a_read_only_canvas_does_not_paste()
    {
        var canvas = (await LoadedAsync()).Canvas;
        canvas.Select(_start.Id);

        Assert.False(canvas.KeyDown(FlowKey.C, Ctrl));
        Assert.False(canvas.CanPaste);

        canvas.KeyDown(FlowKey.A, Ctrl);
        canvas.KeyDown(FlowKey.C, Ctrl);
        canvas.IsReadOnly = true;
        Assert.False(canvas.CanPaste);
        canvas.KeyDown(FlowKey.V, Ctrl);
        Assert.Equal(3, canvas.Definition.Nodes.Count);
    }

    [Fact]
    public async Task The_background_menu_pastes_at_the_pointer_and_enables_only_with_a_clipboard()
    {
        var vm = await LoadedAsync();
        var canvas = vm.Canvas;
        Assert.False(vm.BuildContextMenu(700, 500).Single(i => i.Text == Strings.CommonPaste).IsEnabled);

        canvas.Select(_call.Id);
        canvas.KeyDown(FlowKey.C, Ctrl);
        var paste = vm.BuildContextMenu(700, 500).Single(i => i.Text == Strings.CommonPaste);
        Assert.True(paste.IsEnabled);
        paste.Execute!();

        var copy = canvas.Definition.FindNode(Assert.Single(canvas.SelectedNodeIds))!;
        var expected = FlowGeometry.Snap(new FlowViewport(canvas.Zoom, canvas.OffsetX, canvas.OffsetY).ToCanvas(new FlowPoint(700, 500)));
        Assert.Equal((expected.X, expected.Y), (copy.X, copy.Y));
    }

    [Fact]
    public async Task Dropping_a_connection_on_empty_space_offers_kinds_and_creates_the_connected_node_in_one_step()
    {
        var vm = await LoadedAsync();
        var canvas = vm.Canvas;
        var port = ToScreen(canvas, FlowGeometry.OutputPort(_call, FlowPorts.Out));
        FlowPoint? dropped = null;
        canvas.ConnectionDropped += (_, p) => dropped = p;

        canvas.PointerPressed(port.X, port.Y, FlowPointerButton.Left, FlowModifiers.None);
        canvas.PointerReleased(port.X, 580);

        Assert.Equal(new FlowPoint(port.X, 580), dropped);
        Assert.Equal(3, canvas.Definition.Nodes.Count);
        var menu = vm.BuildDropMenu(port.X, 580);
        menu.Single(i => i.Text == FlowTexts.KindName(FlowNodeKind.Script)).Execute!();

        var node = Assert.Single(canvas.Definition.Nodes, n => n.Kind == FlowNodeKind.Script);
        Assert.Contains(canvas.Definition.Edges, e => e.From == _call.Id && e.Port == FlowPorts.Out && e.To == node.Id);
        canvas.UndoCommand.Execute(null);
        Assert.Equal(3, canvas.Definition.Nodes.Count);
        Assert.Equal(2, canvas.Definition.Edges.Count);
    }

    [Fact]
    public async Task Dropping_a_connection_on_an_invalid_target_reports_it()
    {
        var vm = await LoadedAsync();
        var canvas = vm.Canvas;
        var port = ToScreen(canvas, FlowGeometry.OutputPort(_call, FlowPorts.Out));
        var start = ToScreen(canvas, new FlowPoint(_start.X + FlowGeometry.NodeWidth / 2, _start.Y + 10));
        var rejected = 0;
        canvas.ConnectionRejected += (_, _) => rejected++;
        var lines = _console.Lines.Count;

        canvas.PointerPressed(port.X, port.Y, FlowPointerButton.Left, FlowModifiers.None);
        canvas.PointerReleased(start.X, start.Y);

        Assert.Equal(1, rejected);
        Assert.Equal(2, canvas.Definition.Edges.Count);
        Assert.Equal(lines + 1, _console.Lines.Count);
    }
}
