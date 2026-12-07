using Yaapic.Domain.Flows;
using Yaapic.Localization;
using Yaapic.TestDoubles;
using Yaapic.UI.Abstractions;
using Yaapic.ViewModels.Console;
using Yaapic.ViewModels.Flows;

namespace Yaapic.ViewModels.Tests.Flows;

public sealed class FlowsViewModelSubFlowTests
{
    private readonly InMemoryFlowStore _store = new();
    private readonly FakeDialogService _dialogs = new();
    private readonly FlowNode _call;
    private readonly FlowDefinition _child;
    private readonly FlowDefinition _parent;

    public FlowsViewModelSubFlowTests()
    {
        _child = Linear("Child");
        _call = FlowNode.Create(FlowNodeKind.Flow, "Call child", 200, 0) with { FlowId = _child.Id };
        var start = FlowNode.Create(FlowNodeKind.Start, "Start", 0, 0);
        var end = FlowNode.Create(FlowNodeKind.End, "End", 400, 0);
        _parent = new FlowDefinition(
            Guid.NewGuid(),
            "Parent",
            [],
            [start, _call, end],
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
        await _store.SaveAsync(_child, CancellationToken.None);
        await _store.SaveAsync(_parent, CancellationToken.None);
        var vm = FlowsRig.Create(_store, _dialogs, new ConsoleViewModel());
        await vm.EnsureLoadedAsync();
        return vm;
    }

    private static Task<bool> SelectAsync(FlowsViewModel vm, string name) => vm.SelectAsync(vm.Flows.Single(f => f.Name == name));

    [Fact]
    public async Task The_canvas_summary_follows_a_rename_of_the_called_flow_after_save()
    {
        var vm = await LoadedAsync();
        await SelectAsync(vm, "Child");
        vm.Canvas.Apply(vm.Canvas.Definition with { Name = "Renamed" });
        await vm.SaveCommand.ExecuteAsync(null);
        await SelectAsync(vm, "Parent");

        Assert.Equal("Renamed", vm.Canvas.Nodes.Single(n => n.Id == _call.Id).Summary);
    }

    [Fact]
    public async Task Open_flow_selects_the_called_flow_prompts_with_unsaved_edits_and_cancel_keeps_the_selection()
    {
        var vm = await LoadedAsync();
        await SelectAsync(vm, "Parent");
        vm.Canvas.Select(_call.Id);
        vm.Canvas.Apply(vm.Canvas.Definition with { Name = "Parent edited" });

        vm.Inspector.OpenFlowCommand.Execute(null);

        Assert.Equal(["Parent edited"], _dialogs.UnsavedPrompts);
        Assert.Equal("Parent", vm.SelectedFlow!.Name);

        _dialogs.UnsavedAnswer = UnsavedChoice.Discard;
        vm.Inspector.OpenFlowCommand.Execute(null);

        Assert.Equal("Child", vm.SelectedFlow!.Name);
    }

    [Fact]
    public async Task Deleting_a_called_flow_shows_the_used_by_text_with_the_count()
    {
        var vm = await LoadedAsync();
        await SelectAsync(vm, "Child");
        _dialogs.ConfirmAnswer = false;

        await vm.DeleteCommand.ExecuteAsync(null);
        Assert.Equal([Strings.FlowsDeleteUsedText("Child", 1)], _dialogs.ConfirmMessages);

        await SelectAsync(vm, "Parent");
        await vm.DeleteCommand.ExecuteAsync(null);
        Assert.Equal(Strings.FlowsDeleteText("Parent"), _dialogs.ConfirmMessages[^1]);
    }

    [Fact]
    public async Task A_run_nests_the_child_rows_under_the_flow_row_and_selecting_one_selects_the_flow_node()
    {
        var vm = await LoadedAsync();
        await SelectAsync(vm, "Parent");

        await vm.RunCommand.ExecuteAsync(null);

        Assert.Equal(["Start", "Call child", "Start", "End", "End"], vm.Steps.Select(s => s.NodeName));
        Assert.Equal([0, 1, 2, 3, 4], vm.Steps.Select(s => s.Step.Index));
        Assert.Equal([0, 0, 1, 1, 0], vm.Steps.Select(s => s.Depth));
        Assert.Equal([0d, 0d, 16d, 16d, 0d], vm.Steps.Select(s => s.Indent));
        Assert.Equal([null, null, 1, 1, null], vm.Steps.Select(s => s.ParentIndex));
        Assert.True(vm.Steps[1].HasChildren);
        Assert.Equal("Child", vm.Steps[1].CalledFlowText);
        Assert.Equal("", vm.Steps[0].CalledFlowText);
        Assert.Equal(5, vm.VisibleSteps.Count);

        vm.SelectedStep = vm.Steps[3];
        Assert.Equal(_call.Id, vm.Canvas.SelectedNode?.Id);

        // Nested nodes are not on the canvas, so only the top-level ones carry a badge.
        Assert.Equal(1, vm.Canvas.Nodes.Single(n => n.Id == _call.Id).RunCount);
    }

    [Fact]
    public async Task Collapsing_a_flow_row_hides_its_nested_rows_and_the_failed_filter_keeps_indent()
    {
        var vm = await LoadedAsync();
        await SelectAsync(vm, "Parent");
        await vm.RunCommand.ExecuteAsync(null);

        vm.Steps[1].ToggleCommand.Execute(null);

        Assert.False(vm.Steps[1].IsExpanded);
        Assert.Equal([true, true, false, false, true], vm.Steps.Select(s => s.IsVisible));
        Assert.Equal(["Start", "Call child", "End"], vm.VisibleSteps.Select(s => s.NodeName));

        vm.Steps[1].ToggleCommand.Execute(null);
        Assert.Equal(5, vm.VisibleSteps.Count);
    }

    [Fact]
    public async Task A_cross_flow_error_disables_run()
    {
        var vm = await LoadedAsync();
        await SelectAsync(vm, "Parent");
        Assert.True(vm.RunCommand.CanExecute(null));

        // Child now calls Parent, which calls Child: a cycle.
        await SelectAsync(vm, "Child");
        var loop = FlowNode.Create(FlowNodeKind.Flow, "Loop", 100, 100) with { FlowId = _parent.Id };
        vm.Canvas.Apply(vm.Canvas.Definition with { Nodes = [.. vm.Canvas.Definition.Nodes, loop] });

        Assert.True(vm.Issues.HasErrors);
        Assert.False(vm.RunCommand.CanExecute(null));
    }
}
