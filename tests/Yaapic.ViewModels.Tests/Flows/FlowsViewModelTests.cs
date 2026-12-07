using Yaapic.Domain.Collections;
using Yaapic.Domain.Flows;
using Yaapic.Domain.Http;
using Yaapic.Localization;
using Yaapic.TestDoubles;
using Yaapic.UI.Abstractions;
using Yaapic.ViewModels.Console;
using Yaapic.ViewModels.Flows;

namespace Yaapic.ViewModels.Tests.Flows;

public sealed class FlowsViewModelTests
{
    private readonly InMemoryFlowStore _store = new();
    private readonly FakeDialogService _dialogs = new();
    private readonly ConsoleViewModel _console = new();

    private FlowsViewModel Create() => FlowsRig.Create(_store, _dialogs, _console);

    private async Task<FlowsViewModel> LoadedAsync(params string[] names)
    {
        foreach (var name in names)
        {
            await _store.SaveAsync(FlowDefinition.Create(name), CancellationToken.None);
        }

        var vm = Create();
        await vm.EnsureLoadedAsync();
        return vm;
    }

    private static void Rename(FlowsViewModel vm, string name) => vm.Canvas.Apply(vm.Canvas.Definition with { Name = name });

    [Fact]
    public async Task LoadSortsSelectsTheFirstAndForwardsWarnings()
    {
        _store.Warnings = ["bad file"];
        var vm = await LoadedAsync("beta", "Alpha");

        Assert.Equal(["Alpha", "beta"], vm.Flows.Select(f => f.Name));
        Assert.Equal("Alpha", vm.SelectedFlow!.Name);
        Assert.True(vm.HasFlow);
        Assert.Equal("Alpha", vm.Canvas.Definition.Name);
        Assert.Contains(_console.Lines, l => l.Text.Contains("bad file"));
    }

    [Fact]
    public async Task EmptyStoreHasNoFlow()
    {
        var vm = await LoadedAsync();

        Assert.False(vm.HasFlow);
        Assert.True(vm.Canvas.IsReadOnly);
        Assert.False(vm.IsDirty);
    }

    [Fact]
    public async Task NewFlowGetsUniqueNamesIsSavedAndSelected()
    {
        var vm = await LoadedAsync();

        await vm.NewFlowCommand.ExecuteAsync(null);
        await vm.NewFlowCommand.ExecuteAsync(null);

        Assert.Equal(["New flow", "New flow 2"], vm.Flows.Select(f => f.Name).Order());
        Assert.Equal(2, _store.SaveCount);
        Assert.Equal("New flow 2", vm.SelectedFlow!.Name);
        var start = Assert.Single(vm.Canvas.Definition.Nodes);
        Assert.Equal(FlowNodeKind.Start, start.Kind);
        Assert.False(vm.Canvas.IsReadOnly);
    }

    [Fact]
    public async Task DuplicateRemapsIds()
    {
        var vm = await LoadedAsync();
        await vm.NewFlowCommand.ExecuteAsync(null);
        var end = FlowNode.Create(FlowNodeKind.End, "End", 400, 120);
        var original = vm.Canvas.Definition;
        var start = original.Nodes[0];
        var edge = new FlowEdge(Guid.NewGuid(), start.Id, "out", end.Id);
        vm.Canvas.Apply(original with { Nodes = [start, end], Edges = [edge] });
        await vm.SaveCommand.ExecuteAsync(null);

        await vm.DuplicateCommand.ExecuteAsync(null);

        var copy = vm.Canvas.Definition;
        Assert.Equal("New flow copy", copy.Name);
        Assert.NotEqual(original.Id, copy.Id);
        Assert.Equal(2, copy.Nodes.Count);
        Assert.Empty(copy.Nodes.Select(n => n.Id).Intersect([start.Id, end.Id]));
        var copied = Assert.Single(copy.Edges);
        Assert.NotEqual(edge.Id, copied.Id);
        Assert.Equal(copy.Nodes[0].Id, copied.From);
        Assert.Equal(copy.Nodes[1].Id, copied.To);
        Assert.Equal(2, vm.Flows.Count);
        Assert.False(vm.IsDirty);
    }

    [Fact]
    public async Task DeleteAsksAndSelectsTheNextFlow()
    {
        var vm = await LoadedAsync("a", "b");

        _dialogs.ConfirmAnswer = false;
        await vm.DeleteCommand.ExecuteAsync(null);
        Assert.Equal(2, vm.Flows.Count);
        Assert.Equal(Strings.FlowsDeleteText("a"), Assert.Single(_dialogs.ConfirmMessages));

        _dialogs.ConfirmAnswer = true;
        await vm.DeleteCommand.ExecuteAsync(null);
        Assert.Equal(["b"], vm.Flows.Select(f => f.Name));
        Assert.Equal("b", vm.SelectedFlow!.Name);
        Assert.DoesNotContain((await _store.ListAsync(CancellationToken.None)).Flows, f => f.Name == "a");

        await vm.DeleteCommand.ExecuteAsync(null);
        Assert.False(vm.HasFlow);
    }

    [Fact]
    public async Task EditMakesDirtyAndSaveClearsItAndRenames()
    {
        var vm = await LoadedAsync("a");
        Assert.False(vm.SaveCommand.CanExecute(null));

        Rename(vm, "z");

        Assert.True(vm.IsDirty);
        Assert.True(vm.SelectedFlow!.IsDirty);
        Assert.True(vm.SaveCommand.CanExecute(null));
        Assert.Equal("a", vm.SelectedFlow.Name);

        await vm.SaveCommand.ExecuteAsync(null);

        Assert.False(vm.IsDirty);
        Assert.False(vm.SelectedFlow.IsDirty);
        Assert.Equal("z", vm.SelectedFlow.Name);
        Assert.Equal("z", Assert.Single((await _store.ListAsync(CancellationToken.None)).Flows).Name);
    }

    [Fact]
    public async Task SaveResortsTheList()
    {
        var vm = await LoadedAsync("a", "b");

        Rename(vm, "c");
        await vm.SaveCommand.ExecuteAsync(null);

        Assert.Equal(["b", "c"], vm.Flows.Select(f => f.Name));
    }

    [Theory]
    [InlineData(UnsavedChoice.Save, true, "z")]
    [InlineData(UnsavedChoice.Discard, true, "a")]
    [InlineData(UnsavedChoice.Cancel, false, "a")]
    public async Task SwitchingWithEditsAsks(UnsavedChoice answer, bool switched, string savedName)
    {
        var vm = await LoadedAsync("a", "b");
        var first = vm.Flows[0];
        Rename(vm, "z");
        _dialogs.UnsavedAnswer = answer;

        var result = await vm.SelectAsync(vm.Flows[1]);

        Assert.Equal(switched, result);
        Assert.Equal(["z"], _dialogs.UnsavedPrompts);
        Assert.Equal(!switched, ReferenceEquals(vm.SelectedFlow, first));
        Assert.Equal(switched ? "b" : "z", vm.Canvas.Definition.Name);
        var stored = (await _store.ListAsync(CancellationToken.None)).Flows;
        Assert.Contains(stored, f => f.Name == savedName);
        Assert.Equal(!switched, vm.IsDirty);
    }

    [Fact]
    public async Task SaveFailureKeepsDirtyAndShowsTheMessage()
    {
        var vm = await LoadedAsync("a");
        Rename(vm, "z");
        _store.FailureMessage = "disk full";

        await vm.SaveCommand.ExecuteAsync(null);

        Assert.True(vm.IsDirty);
        Assert.Equal("a", vm.SelectedFlow!.Name);
        Assert.Equal(Strings.FlowsSaveFailed("disk full"), Assert.Single(_dialogs.ConfirmMessages));
    }

    [Fact]
    public async Task RequestTreeChangeRefreshesNodeSummaries()
    {
        var vm = await LoadedAsync();
        await vm.NewFlowCommand.ExecuteAsync(null);
        var request = HttpRequestDefinition.Create("Back");
        var node = FlowNode.Create(FlowNodeKind.Request, "Call", 300, 120) with { RequestId = request.Id };
        vm.Canvas.Apply(vm.Canvas.Definition with { Nodes = [.. vm.Canvas.Definition.Nodes, node] });
        Assert.Equal(Strings.FlowsMissingRequest, vm.Canvas.Nodes[1].Summary);

        vm.SetTree([CollectionNode.ForRequest(request)]);

        Assert.Equal("GET Back", vm.Canvas.Nodes[1].Summary);
    }

    [Fact]
    public async Task OpenRequestIsForwarded()
    {
        var vm = await LoadedAsync("a");
        Guid? opened = null;
        vm.OpenRequestRequested += (_, id) => opened = id;
        var request = HttpRequestDefinition.Create("Back");
        var node = FlowNode.Create(FlowNodeKind.Request, "Call", 300, 120) with { RequestId = request.Id };
        vm.Canvas.Apply(vm.Canvas.Definition with { Nodes = [.. vm.Canvas.Definition.Nodes, node] });
        vm.Canvas.Select(node.Id);

        vm.Inspector.OpenRequestCommand.Execute(null);

        Assert.Equal(request.Id, opened);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void Summary_counts_use_singular_only_for_one_in_english(int n, bool plural) =>
        Assert.Equal(plural, FlowTexts.Count(n, "one", "other") == "other");

    [Theory]
    [InlineData(UnsavedChoice.Cancel, 1, "a")]
    [InlineData(UnsavedChoice.Save, 2, "z")]
    [InlineData(UnsavedChoice.Discard, 2, "a")]
    public async Task NewFlowWithEditsAsksFirst(UnsavedChoice answer, int count, string savedName)
    {
        var vm = await LoadedAsync("a");
        Rename(vm, "z");
        _dialogs.UnsavedAnswer = answer;

        await vm.NewFlowCommand.ExecuteAsync(null);

        Assert.Equal(["z"], _dialogs.UnsavedPrompts);
        var stored = (await _store.ListAsync(CancellationToken.None)).Flows;
        Assert.Equal(count, stored.Count);
        Assert.Contains(stored, f => f.Name == savedName);
        Assert.Equal(count, vm.Flows.Count);
    }

    [Fact]
    public async Task DuplicateWithEditsCanceledChangesNothing()
    {
        var vm = await LoadedAsync("a");
        Rename(vm, "z");

        await vm.DuplicateCommand.ExecuteAsync(null);

        Assert.Single(vm.Flows);
        Assert.Single((await _store.ListAsync(CancellationToken.None)).Flows);
    }
}
