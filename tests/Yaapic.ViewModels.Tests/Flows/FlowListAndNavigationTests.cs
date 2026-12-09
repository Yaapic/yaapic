using Yaapic.Core.Flows.Canvas;
using Yaapic.Domain.Flows;
using Yaapic.Localization;
using Yaapic.TestDoubles;
using Yaapic.UI.Abstractions;
using Yaapic.ViewModels.Console;
using Yaapic.ViewModels.Flows;

namespace Yaapic.ViewModels.Tests.Flows;

// F-13 (empty-flow guidance), F-14 (flow list search, rename, menu, last run) and F-15 (sub-flow navigation) of the flows UX audit.
public sealed class FlowListAndNavigationTests
{
    private readonly InMemoryFlowStore _store = new();
    private readonly FakeDialogService _dialogs = new();
    private readonly FlowNode _call;
    private readonly FlowDefinition _child;
    private readonly FlowDefinition _parent;

    public FlowListAndNavigationTests()
    {
        _child = Linear("Child");
        _call = FlowNode.Create(FlowNodeKind.Flow, "Call child", 200, 0) with { FlowId = _child.Id };
        var start = FlowNode.Create(FlowNodeKind.Start, "Start", 0, 0);
        var end = FlowNode.Create(FlowNodeKind.End, "End", 400, 0);
        _parent = new FlowDefinition(
            Guid.NewGuid(), "Parent", [], [start, _call, end],
            [new FlowEdge(Guid.NewGuid(), start.Id, FlowPorts.Out, _call.Id), new FlowEdge(Guid.NewGuid(), _call.Id, FlowPorts.Out, end.Id)]);
    }

    private static FlowDefinition Linear(string name)
    {
        var start = FlowNode.Create(FlowNodeKind.Start, "Start", 0, 0);
        var end = FlowNode.Create(FlowNodeKind.End, "End", 200, 0);
        return new FlowDefinition(Guid.NewGuid(), name, [], [start, end], [new FlowEdge(Guid.NewGuid(), start.Id, FlowPorts.Out, end.Id)]);
    }

    private async Task<FlowsViewModel> LoadedAsync()
    {
        await _store.SaveAsync(_child, TestContext.Current.CancellationToken);
        await _store.SaveAsync(_parent, TestContext.Current.CancellationToken);
        var vm = FlowsRig.Create(_store, _dialogs, new ConsoleViewModel());
        await vm.EnsureLoadedAsync();
        vm.Canvas.SetViewportSize(800, 600);
        return vm;
    }

    private static Task<bool> SelectAsync(FlowsViewModel vm, string name) => vm.SelectAsync(vm.Flows.Single(f => f.Name == name));

    // F-13

    [Fact]
    public async Task Guidance_shows_while_the_flow_has_only_Start_and_adds_a_connected_request()
    {
        var vm = await LoadedAsync();
        await vm.NewFlowCommand.ExecuteAsync(null);
        Assert.True(vm.ShowEmptyGuidance);

        vm.AddRequestNodeCommand.Execute(null);

        Assert.False(vm.ShowEmptyGuidance);
        Assert.Contains(vm.Canvas.Definition.Nodes, n => n.Kind == FlowNodeKind.Request);
        Assert.Single(vm.Canvas.Definition.Edges);
    }

    [Fact]
    public async Task Guidance_is_hidden_for_a_flow_with_nodes_and_without_a_flow()
    {
        var vm = await LoadedAsync();
        await SelectAsync(vm, "Parent");
        Assert.False(vm.ShowEmptyGuidance);

        var empty = FlowsRig.Create(new InMemoryFlowStore(), _dialogs, new ConsoleViewModel());
        Assert.False(empty.ShowEmptyGuidance);
    }

    // F-14

    [Fact]
    public async Task Search_filters_the_list_by_name_and_keeps_the_selection()
    {
        var vm = await LoadedAsync();
        await SelectAsync(vm, "Parent");

        vm.FlowSearch = "chi";
        Assert.Equal(["Child"], vm.FilteredFlows.Select(f => f.Name));
        Assert.Equal("Parent", vm.SelectedFlow?.Name);

        vm.FlowSearch = "zzz";
        Assert.Empty(vm.FilteredFlows);
        Assert.True(vm.NoFlowMatches);

        vm.FlowSearch = "";
        Assert.Equal(["Child", "Parent"], vm.FilteredFlows.Select(f => f.Name));
        Assert.False(vm.NoFlowMatches);
    }

    [Fact]
    public async Task A_new_flow_joins_the_filtered_list_only_when_it_matches()
    {
        var vm = await LoadedAsync();
        vm.FlowSearch = "Parent";

        await vm.NewFlowCommand.ExecuteAsync(null);

        Assert.Equal(["Parent"], vm.FilteredFlows.Select(f => f.Name));
        Assert.Equal(3, vm.Flows.Count);
    }

    [Fact]
    public async Task Rename_saves_an_unedited_flow()
    {
        var vm = await LoadedAsync();
        await SelectAsync(vm, "Child");
        _dialogs.PromptAnswers.Enqueue("  Kid ");

        await vm.RenameCommand.ExecuteAsync(null);

        Assert.Equal("Kid", vm.SelectedFlow?.Name);
        Assert.False(vm.IsDirty);
        Assert.Equal("Kid", (await _store.ListAsync(TestContext.Current.CancellationToken)).Flows.Single(f => f.Id == _child.Id).Name);
        Assert.Equal(Strings.FlowsRenameTitle, _dialogs.Prompts.Single().Title);
        Assert.Equal("Child", _dialogs.Prompts.Single().Initial);
    }

    [Fact]
    public async Task Rename_with_unsaved_edits_stays_unsaved_and_a_canceled_prompt_changes_nothing()
    {
        var vm = await LoadedAsync();
        await SelectAsync(vm, "Child");
        await vm.RenameCommand.ExecuteAsync(null);
        Assert.Equal("Child", vm.Canvas.Definition.Name);

        vm.Canvas.Apply(vm.Canvas.Definition with { Variables = [new("a", "1")] });
        _dialogs.PromptAnswers.Enqueue("Kid");
        await vm.RenameCommand.ExecuteAsync(null);

        Assert.Equal("Kid", vm.Canvas.Definition.Name);
        Assert.True(vm.IsDirty);
        Assert.Equal("Child", (await _store.ListAsync(TestContext.Current.CancellationToken)).Flows.Single(f => f.Id == _child.Id).Name);
    }

    [Fact]
    public async Task The_flow_list_menu_offers_new_rename_duplicate_and_delete()
    {
        var vm = await LoadedAsync();
        await SelectAsync(vm, "Child");

        var menu = vm.BuildFlowListMenu();

        Assert.Equal(
            [Strings.FlowsNew, Strings.CommonRename, Strings.CommonDuplicate, Strings.CommonDelete, FlowMenuItem.Separator.Text,
             Strings.FlowsImport, Strings.FlowsExport, Strings.FlowsExportAll],
            menu.Select(m => m.Text));
        Assert.All(menu.Take(4), m => Assert.True(m.IsEnabled));
        Assert.All(menu.Skip(5), m => Assert.False(m.IsEnabled)); // no flow format given to this view model
        menu[2].Execute!();
        await Task.Delay(100, TestContext.Current.CancellationToken);
        Assert.Contains(vm.Flows, f => f.Name.StartsWith("Child ", StringComparison.Ordinal));
    }

    [Fact]
    public async Task The_last_run_outcome_is_kept_on_the_list_item()
    {
        var vm = await LoadedAsync();
        var item = vm.Flows.Single(f => f.Name == "Child");
        await vm.SelectAsync(item);
        Assert.False(item.HasLastRun);

        await vm.RunCommand.ExecuteAsync(null);

        Assert.Equal(FlowListRun.Passed, item.LastRun);
        Assert.Equal(Strings.FlowsLastRunPassed, item.LastRunText);
        await SelectAsync(vm, "Parent");
        Assert.Equal(FlowListRun.Passed, item.LastRun);
    }

    // F-15

    [Fact]
    public async Task Opening_a_called_flow_fills_the_breadcrumb_and_Back_returns()
    {
        var vm = await LoadedAsync();
        await SelectAsync(vm, "Parent");
        Assert.False(vm.CanGoBack);
        Assert.Equal("", vm.Breadcrumb);

        await vm.OpenCalledFlowAsync(_child.Id);

        Assert.Equal("Child", vm.SelectedFlow?.Name);
        Assert.Equal("Parent > Child", vm.Breadcrumb);
        Assert.True(vm.BackCommand.CanExecute(null));

        await vm.BackCommand.ExecuteAsync(null);

        Assert.Equal("Parent", vm.SelectedFlow?.Name);
        Assert.False(vm.CanGoBack);
        Assert.Equal("", vm.Breadcrumb);
    }

    [Fact]
    public async Task Alt_Left_goes_back_and_does_not_move_the_selection()
    {
        var vm = await LoadedAsync();
        await SelectAsync(vm, "Parent");
        await vm.OpenCalledFlowAsync(_child.Id);

        Assert.False(vm.Canvas.KeyDown(FlowKey.Left, FlowModifiers.Alt));
        Assert.True(vm.HandleShortcut(FlowKey.Left, FlowModifiers.Alt));
        await Task.Delay(100, TestContext.Current.CancellationToken);

        Assert.Equal("Parent", vm.SelectedFlow?.Name);
    }

    [Fact]
    public async Task A_double_click_on_a_sub_flow_node_opens_its_target()
    {
        var vm = await LoadedAsync();
        await SelectAsync(vm, "Parent");
        var b = FlowGeometry.Bounds(_call);
        var at = new FlowViewport(vm.Canvas.Zoom, vm.Canvas.OffsetX, vm.Canvas.OffsetY).ToScreen(new FlowPoint(b.X + b.Width / 2, b.Y + b.Height / 2));

        vm.Canvas.Activate(at.X, at.Y);
        await Task.Delay(100, TestContext.Current.CancellationToken);

        Assert.Equal("Child", vm.SelectedFlow?.Name);
        Assert.Equal("Parent > Child", vm.Breadcrumb);
    }

    [Fact]
    public async Task A_double_click_on_a_request_node_asks_to_open_the_request()
    {
        var request = FlowNode.Create(FlowNodeKind.Request, "Call", 200, 0) with { RequestId = Guid.NewGuid() };
        var flow = _parent with { Nodes = [.. _parent.Nodes, request] };
        await _store.SaveAsync(flow, TestContext.Current.CancellationToken);
        var vm = FlowsRig.Create(_store, _dialogs, new ConsoleViewModel());
        await vm.EnsureLoadedAsync();
        vm.Canvas.SetViewportSize(800, 600);
        Guid? opened = null;
        vm.OpenRequestRequested += (_, id) => opened = id;
        var b = FlowGeometry.Bounds(request);
        var at = new FlowViewport(vm.Canvas.Zoom, vm.Canvas.OffsetX, vm.Canvas.OffsetY).ToScreen(new FlowPoint(b.X + b.Width / 2, b.Y + b.Height / 2));

        vm.Canvas.Activate(at.X, at.Y);
        await Task.Delay(50, TestContext.Current.CancellationToken);

        Assert.Equal(request.RequestId, opened);
    }

    [Fact]
    public async Task Leaving_with_unsaved_edits_asks_and_a_cancel_keeps_the_flow_and_the_trail()
    {
        var vm = await LoadedAsync();
        await SelectAsync(vm, "Parent");
        vm.Canvas.Apply(vm.Canvas.Definition with { Variables = [new("a", "1")] });
        _dialogs.UnsavedAnswer = UnsavedChoice.Cancel;

        await vm.OpenCalledFlowAsync(_child.Id);

        Assert.Equal(["Parent"], _dialogs.UnsavedPrompts);
        Assert.Equal("Parent", vm.SelectedFlow?.Name);
        Assert.False(vm.CanGoBack);

        _dialogs.UnsavedAnswer = UnsavedChoice.Save;
        await vm.OpenCalledFlowAsync(_child.Id);

        Assert.Equal("Child", vm.SelectedFlow?.Name);
        Assert.Equal("Parent > Child", vm.Breadcrumb);
        Assert.Single((await _store.ListAsync(TestContext.Current.CancellationToken)).Flows.Single(f => f.Id == _parent.Id).Variables);
    }

    [Fact]
    public async Task Choosing_a_flow_in_the_list_clears_the_trail()
    {
        var vm = await LoadedAsync();
        await SelectAsync(vm, "Parent");
        await vm.OpenCalledFlowAsync(_child.Id);
        Assert.True(vm.CanGoBack);

        await SelectAsync(vm, "Parent");

        Assert.False(vm.CanGoBack);
        Assert.Equal("", vm.Breadcrumb);
    }
}
