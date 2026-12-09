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

// F-05 (section and canvas shortcuts) and F-07 (canvas context menu) of the flows UX audit.
public sealed class FlowShortcutsAndMenuTests
{
    private const FlowModifiers Ctrl = FlowModifiers.Control;

    private readonly InMemoryFlowStore _store = new();
    private readonly HttpRequestDefinition _request = HttpRequestDefinition.Create("get") with { Url = "http://h/a" };
    private readonly FlowNode _start = FlowNode.Create(FlowNodeKind.Start, "Start", 0, 0);
    private readonly FlowNode _call;
    private readonly FlowNode _end = FlowNode.Create(FlowNodeKind.End, "End", 800, 0);
    private readonly FlowEdge _edge;

    public FlowShortcutsAndMenuTests()
    {
        _call = FlowNode.Create(FlowNodeKind.Request, "Call", 400, 0) with { RequestId = _request.Id };
        _edge = new FlowEdge(Guid.NewGuid(), _start.Id, FlowPorts.Out, _call.Id);
    }

    private async Task<FlowsViewModel> LoadedAsync()
    {
        var flow = new FlowDefinition(
            Guid.NewGuid(), "flow", [], [_start, _call, _end],
            [_edge, new FlowEdge(Guid.NewGuid(), _call.Id, FlowPorts.Out, _end.Id)]);
        await _store.SaveAsync(flow, TestContext.Current.CancellationToken);
        var vm = FlowsRig.Create(_store, new FakeDialogService(), new ConsoleViewModel());
        vm.SetTree([CollectionNode.ForRequest(_request)]);
        await vm.EnsureLoadedAsync();
        vm.Canvas.SetViewportSize(800, 600);
        return vm;
    }

    private static FlowPoint Screen(FlowCanvasViewModel canvas, FlowNode node)
    {
        var b = FlowGeometry.Bounds(node);
        return new FlowViewport(canvas.Zoom, canvas.OffsetX, canvas.OffsetY).ToScreen(new FlowPoint(b.X + b.Width / 2, b.Y + b.Height / 2));
    }

    [Fact]
    public async Task Ctrl_S_saves_an_edited_flow()
    {
        var vm = await LoadedAsync();
        vm.Canvas.Apply(vm.Canvas.Definition with { Name = "edited" });
        var saves = _store.SaveCount;

        Assert.True(vm.HandleShortcut(FlowKey.S, Ctrl));
        await Task.Delay(50, TestContext.Current.CancellationToken);

        Assert.Equal(saves + 1, _store.SaveCount);
        Assert.False(vm.IsDirty);
    }

    [Fact]
    public async Task F5_and_Ctrl_Enter_run_the_flow()
    {
        var vm = await LoadedAsync();
        Assert.True(vm.HandleShortcut(FlowKey.F5, FlowModifiers.None));
        await WaitForResultAsync(vm);
        vm.RunCommand.NotifyCanExecuteChanged();

        vm.Canvas.IsReadOnly = false;
        Assert.True(vm.HandleShortcut(FlowKey.Enter, Ctrl));
        await WaitForResultAsync(vm);

        Assert.True(vm.HasResult);
    }

    [Fact]
    public async Task Section_shortcuts_do_nothing_without_a_flow_and_ignore_other_keys()
    {
        var empty = FlowsRig.Create(_store, new FakeDialogService(), new ConsoleViewModel());
        Assert.False(empty.HandleShortcut(FlowKey.S, Ctrl));
        Assert.False(empty.HandleShortcut(FlowKey.F5, FlowModifiers.None));

        var vm = await LoadedAsync();
        Assert.False(vm.HandleShortcut(FlowKey.S, FlowModifiers.None));
        Assert.False(vm.HandleShortcut(FlowKey.Enter, FlowModifiers.None));
        Assert.False(vm.HandleShortcut(FlowKey.F5, Ctrl));
    }

    private static async Task WaitForResultAsync(FlowsViewModel vm)
    {
        for (var i = 0; i < 100 && (!vm.HasResult || vm.IsRunning); i++)
        {
            await Task.Delay(20, TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public async Task Ctrl_A_selects_every_node_and_clears_the_edge()
    {
        var vm = await LoadedAsync();

        Assert.True(vm.Canvas.KeyDown(FlowKey.A, Ctrl));

        Assert.Equal(3, vm.Canvas.SelectedNodeIds.Count);
        Assert.False(vm.Canvas.KeyDown(FlowKey.A, FlowModifiers.None));
    }

    [Fact]
    public async Task F2_asks_to_rename_only_with_one_selected_node()
    {
        var vm = await LoadedAsync();
        var raised = 0;
        vm.Canvas.RenameRequested += (_, _) => raised++;

        Assert.False(vm.Canvas.KeyDown(FlowKey.F2, FlowModifiers.None));
        vm.Canvas.Select(_call.Id);
        Assert.True(vm.Canvas.KeyDown(FlowKey.F2, FlowModifiers.None));
        vm.Canvas.KeyDown(FlowKey.A, Ctrl);
        Assert.False(vm.Canvas.KeyDown(FlowKey.F2, FlowModifiers.None));

        Assert.Equal(1, raised);
    }

    [Fact]
    public async Task Zoom_and_fit_keys_need_Control()
    {
        var vm = await LoadedAsync();
        var zoom = vm.Canvas.Zoom;

        Assert.True(vm.Canvas.KeyDown(FlowKey.Plus, Ctrl));
        Assert.True(vm.Canvas.Zoom > zoom);
        Assert.True(vm.Canvas.KeyDown(FlowKey.Minus, Ctrl));
        Assert.Equal(zoom, vm.Canvas.Zoom, 6);
        vm.Canvas.PointerWheel(120 * 5, 0, 0);
        Assert.True(vm.Canvas.KeyDown(FlowKey.Zero, Ctrl));
        Assert.Equal(zoom, vm.Canvas.Zoom, 6);
        Assert.False(vm.Canvas.KeyDown(FlowKey.Plus, FlowModifiers.None));
        Assert.False(vm.Canvas.KeyDown(FlowKey.Zero, FlowModifiers.None));
    }

    [Fact]
    public async Task Add_node_at_puts_an_unconnected_node_under_the_pointer_in_one_undo_step()
    {
        var vm = await LoadedAsync();
        var canvas = vm.Canvas;
        var before = canvas.Definition;
        var screen = new FlowViewport(canvas.Zoom, canvas.OffsetX, canvas.OffsetY).ToScreen(new FlowPoint(1000, 1000));

        canvas.AddNodeAt(FlowNodeKind.Delay, screen.X, screen.Y);

        var added = canvas.Definition.Nodes.Single(n => n.Kind == FlowNodeKind.Delay);
        Assert.Equal(FlowGeometry.Snap(new FlowPoint(1000, 1000)), new FlowPoint(added.X, added.Y));
        Assert.Equal(before.Edges, canvas.Definition.Edges);
        Assert.Equal(added.Id, canvas.SelectedNode?.Id);
        canvas.UndoCommand.Execute(null);
        Assert.Equal(before, canvas.Definition);
    }

    [Fact]
    public async Task Add_node_at_ignores_start_and_read_only()
    {
        var vm = await LoadedAsync();
        var before = vm.Canvas.Definition;

        vm.Canvas.AddNodeAt(FlowNodeKind.Start, 10, 10);
        vm.Canvas.IsReadOnly = true;
        vm.Canvas.AddNodeAt(FlowNodeKind.End, 10, 10);

        Assert.Equal(before, vm.Canvas.Definition);
    }

    [Fact]
    public async Task Duplicate_copies_the_selected_nodes_but_never_the_start_node()
    {
        var vm = await LoadedAsync();
        vm.Canvas.KeyDown(FlowKey.A, Ctrl);

        vm.Canvas.DuplicateSelection();

        var nodes = vm.Canvas.Definition.Nodes;
        Assert.Equal(5, nodes.Count);
        Assert.Single(nodes, n => n.Kind == FlowNodeKind.Start);
        var copy = nodes.Single(n => n.Kind == FlowNodeKind.Request && n.Id != _call.Id);
        Assert.Equal(_request.Id, copy.RequestId);
        Assert.Equal(2, vm.Canvas.SelectedNodeIds.Count);
        Assert.Equal(2, vm.Canvas.Definition.Edges.Count);
    }

    [Fact]
    public async Task The_node_menu_selects_the_node_and_lists_its_actions()
    {
        var vm = await LoadedAsync();
        var at = Screen(vm.Canvas, _call);

        var menu = vm.BuildContextMenu(at.X, at.Y);

        Assert.Equal(_call.Id, vm.Canvas.SelectedNode?.Id);
        Assert.Equal(
            [Strings.CommonRename, Strings.CommonCut, Strings.CommonCopy, Strings.CommonPaste, Strings.CommonDuplicate, Strings.CommonDelete, "", Strings.FlowsInspectorOpenRequest],
            menu.Select(i => i.Text));
        Assert.All(menu.Where(i => !i.IsSeparator && i.Text != Strings.CommonPaste), i => Assert.True(i.IsEnabled));
        menu[5].Execute!();
        Assert.DoesNotContain(vm.Canvas.Definition.Nodes, n => n.Id == _call.Id);
    }

    [Fact]
    public async Task The_node_menu_opens_the_request_and_renames()
    {
        var vm = await LoadedAsync();
        Guid? opened = null;
        vm.OpenRequestRequested += (_, id) => opened = id;
        var renames = 0;
        vm.Canvas.RenameRequested += (_, _) => renames++;
        var at = Screen(vm.Canvas, _call);
        var menu = vm.BuildContextMenu(at.X, at.Y);

        menu[0].Execute!();
        menu[7].Execute!();

        Assert.Equal(1, renames);
        Assert.Equal(_request.Id, opened);
    }

    [Fact]
    public async Task The_start_node_menu_cannot_delete_or_duplicate()
    {
        var vm = await LoadedAsync();
        var at = Screen(vm.Canvas, _start);

        var menu = vm.BuildContextMenu(at.X, at.Y);

        Assert.False(menu[4].IsEnabled);
        Assert.False(menu[5].IsEnabled);
        Assert.True(menu[0].IsEnabled);
    }

    [Fact]
    public async Task Right_clicking_a_selected_node_keeps_a_multiple_selection()
    {
        var vm = await LoadedAsync();
        vm.Canvas.KeyDown(FlowKey.A, Ctrl);
        var at = Screen(vm.Canvas, _call);

        var menu = vm.BuildContextMenu(at.X, at.Y);

        Assert.Equal(3, vm.Canvas.SelectedNodeIds.Count);
        Assert.False(menu[0].IsEnabled);
    }

    [Fact]
    public async Task The_edge_menu_deletes_the_edge()
    {
        var vm = await LoadedAsync();
        var c = FlowGeometry.Edge(FlowGeometry.OutputPort(_start, FlowPorts.Out), FlowGeometry.InputPort(_call));
        var mid = new FlowViewport(vm.Canvas.Zoom, vm.Canvas.OffsetX, vm.Canvas.OffsetY).ToScreen(
            new FlowPoint((c.P0.X + 3 * c.P1.X + 3 * c.P2.X + c.P3.X) / 8, (c.P0.Y + 3 * c.P1.Y + 3 * c.P2.Y + c.P3.Y) / 8));

        var menu = vm.BuildContextMenu(mid.X, mid.Y);

        var item = Assert.Single(menu);
        Assert.Equal(Strings.CommonDelete, item.Text);
        item.Execute!();
        Assert.DoesNotContain(vm.Canvas.Definition.Edges, e => e.Id == _edge.Id);
    }

    [Fact]
    public async Task The_background_menu_adds_a_node_here_by_kind_and_fits()
    {
        var vm = await LoadedAsync();
        var (x, y) = (700.0, 500.0);

        var menu = vm.BuildContextMenu(x, y);

        Assert.Equal([Strings.FlowsAddNodeHere, Strings.CommonPaste, Strings.FlowsFit, Strings.FlowsTidy], menu.Select(i => i.Text));
        var kinds = menu[0].Children!;
        Assert.Equal(Enum.GetValues<FlowNodeKind>().Count(k => k != FlowNodeKind.Start), kinds.Count);
        kinds.Single(k => k.Text == FlowTexts.KindName(FlowNodeKind.Script)).Execute!();
        Assert.Single(vm.Canvas.Definition.Nodes, n => n.Kind == FlowNodeKind.Script);
    }

    [Fact]
    public async Task Several_selected_nodes_get_an_arrange_submenu_and_the_toolbar_menu_ends_with_tidy()
    {
        var vm = await LoadedAsync();
        vm.Canvas.KeyDown(FlowKey.A, FlowModifiers.Control);
        var centre = vm.Canvas.KeyboardContextPoint();

        var arrange = vm.BuildContextMenu(centre.X, centre.Y)[^1];

        Assert.Equal(Strings.FlowsArrange, arrange.Text);
        Assert.Equal(
            [Strings.FlowsAlignLeft, Strings.FlowsAlignTop, Strings.FlowsDistributeHorizontally, Strings.FlowsDistributeVertically],
            arrange.Children!.Select(i => i.Text));
        var toolbar = vm.BuildArrangeMenu();
        Assert.Equal(Strings.FlowsTidy, toolbar[^1].Text);
        Assert.True(toolbar[^1].IsEnabled);
    }

    [Fact]
    public async Task The_background_menu_cannot_add_while_read_only()
    {
        var vm = await LoadedAsync();
        vm.Canvas.IsReadOnly = true;

        var menu = vm.BuildContextMenu(700, 500);

        Assert.All(menu[0].Children!, k => Assert.False(k.IsEnabled));
    }

    [Fact]
    public async Task The_keyboard_menu_point_is_the_selected_node_centre_or_the_view_centre()
    {
        var vm = await LoadedAsync();
        Assert.Equal(new FlowPoint(400, 300), vm.Canvas.KeyboardContextPoint());

        vm.Canvas.Select(_call.Id);

        Assert.Equal(Screen(vm.Canvas, _call), vm.Canvas.KeyboardContextPoint());
    }
}
