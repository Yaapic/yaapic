using System.Text;
using Yaapic.Core.Flows;
using Yaapic.Core.Http;
using Yaapic.Domain.Collections;
using Yaapic.Domain.Flows;
using Yaapic.Domain.Http;
using Yaapic.TestDoubles;
using Yaapic.ViewModels.Console;
using Yaapic.ViewModels.Flows;

namespace Yaapic.ViewModels.Tests.Flows;

public sealed class FlowSendAgainAndHistoryTests
{
    private readonly InMemoryFlowStore _store = new();
    private readonly HttpRequestDefinition _request = HttpRequestDefinition.Create("get") with { Url = "http://h/a" };
    private int _sent;

    // Answers "body N" for the Nth send.
    private FakeHttpTransport Counting() => new((r, _) => Task.FromResult(SendResult.Success(new HttpResponseData(
        200, "OK", [], Encoding.UTF8.GetBytes($"body {++_sent}"), TimeSpan.FromMilliseconds(5), r.Url))));

    private async Task<FlowsViewModel> LoadedAsync(params string[] names)
    {
        var start = FlowNode.Create(FlowNodeKind.Start, "Start", 0, 0);
        var call = FlowNode.Create(FlowNodeKind.Request, "Call", 200, 0) with { RequestId = _request.Id };
        foreach (var name in names)
        {
            await _store.SaveAsync(
                new FlowDefinition(Guid.NewGuid(), name, [], [start, call], [new FlowEdge(Guid.NewGuid(), start.Id, FlowPorts.Out, call.Id)]),
                CancellationToken.None);
        }

        var vm = FlowsRig.Create(_store, new FakeDialogService(), new ConsoleViewModel(), Counting());
        vm.SetTree([CollectionNode.ForRequest(_request)]);
        await vm.EnsureLoadedAsync();
        return vm;
    }

    [Fact]
    public async Task Send_again_sends_the_request_alone_and_shows_the_new_response()
    {
        var vm = await LoadedAsync("f");
        await vm.RunCommand.ExecuteAsync(null);
        vm.SelectedStep = vm.Steps[0];
        Assert.False(vm.SendAgainCommand.CanExecute(null));
        vm.SelectedStep = vm.Steps[1];
        Assert.Equal("body 1", vm.SelectedStep.ResponseBody);

        await vm.SendAgainCommand.ExecuteAsync(null);

        Assert.Equal(2, _sent);
        Assert.Equal(2, vm.Steps.Count);
        Assert.Equal("body 2", vm.SelectedStep!.ResponseBody);
        Assert.Same(vm.Steps[1], vm.SelectedStep);
        Assert.Equal("body 1", Encoding.UTF8.GetString(vm.Result!.Steps[1].Response!.Body));
    }

    [Fact]
    public async Task Each_flow_keeps_its_last_five_runs_and_the_picker_shows_the_picked_one()
    {
        var vm = await LoadedAsync("f", "g");
        Assert.False(vm.HasRunChoices);
        for (int i = 0; i < 6; i++)
        {
            await vm.RunCommand.ExecuteAsync(null);
        }

        Assert.Equal(5, vm.RunChoices.Count);
        Assert.True(vm.HasRunChoices);
        Assert.Same(vm.Result, vm.SelectedRun!.Result);
        Assert.Equal("body 6", vm.Steps[1].ResponseBody);

        vm.SelectedRun = vm.RunChoices[4];

        Assert.Same(vm.RunChoices[4].Result, vm.Result);
        Assert.Equal("body 2", vm.Steps[1].ResponseBody);

        await vm.SelectAsync(vm.Flows.Single(f => f.Name == "g"));
        Assert.Empty(vm.RunChoices);
        Assert.False(vm.HasResult);
        await vm.SelectAsync(vm.Flows.Single(f => f.Name == "f"));
        Assert.Equal(5, vm.RunChoices.Count);
        Assert.Equal("body 6", vm.Steps[1].ResponseBody);
    }
}
