using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using Yaapic.Core.Flows;
using Yaapic.Core.Http;
using Yaapic.Core.Runner;
using Yaapic.Core.Scripting;
using Yaapic.Core.Storage;
using Yaapic.Core.Variables;
using Yaapic.Domain.Collections;
using Yaapic.Domain.Environments;
using Yaapic.Domain.Flows;
using Yaapic.Domain.Http;
using Yaapic.Domain.Scripting;
using Yaapic.Localization;
using Yaapic.TestDoubles;
using Yaapic.ViewModels.Console;
using Yaapic.ViewModels.Flows;
using Yaapic.ViewModels.Runner;

namespace Yaapic.ViewModels.Tests.Flows;

// Builds a FlowsViewModel on fake senders, as the Runner tests do.
internal static class FlowsRig
{
    public static FlowsViewModel Create(
        IFlowStore store,
        FakeDialogService dialogs,
        ConsoleViewModel console,
        FakeHttpTransport? transport = null,
        FakeScriptEngine? engine = null,
        FakeVariableScopeProvider? provider = null,
        IFlowBundleFormat? format = null,
        Yaapic.Core.Import.IImportInputReader? files = null)
    {
        transport ??= new FakeHttpTransport((r, _) => Task.FromResult(
            SendResult.Success(new HttpResponseData(200, "OK", [], [1], TimeSpan.FromMilliseconds(5), r.Url))));
        ScriptEngineRegistry registry = new();
        registry.Add(engine ?? new FakeScriptEngine(i => ScriptRunResult.Skipped(i.Phase, i.Origin, i.Block.Language)));
        var time = new ManualTimeProvider(DateTimeOffset.UnixEpoch);
        var scopes = new VariableScopeRunSource(provider ?? new FakeVariableScopeProvider());
        var sender = new RequestSender(transport);
        return new FlowsViewModel(
            store,
            dialogs,
            console,
            new RunStepExecutor(new ScriptedRequestSender(sender, registry, time), new FakeScriptChainProvider(), scopes),
            new FlowScriptRunner(sender, registry, time, scopes),
            time,
            flowFormat: format,
            files: files);
    }
}

public sealed class FlowsViewModelRunTests
{
    private readonly InMemoryFlowStore _store = new();
    private readonly FakeDialogService _dialogs = new();
    private readonly ConsoleViewModel _console = new();
    private readonly HttpRequestDefinition _request = HttpRequestDefinition.Create("get") with { Url = "http://h/a" };
    private readonly FlowNode _start = FlowNode.Create(FlowNodeKind.Start, "Start", 0, 0);
    private readonly FlowNode _call;
    private readonly FlowNode _check = FlowNode.Create(FlowNodeKind.Assert, "Check", 400, 0) with
    {
        Checks = [new FlowCheck(FlowValueSources.Status, "", FlowOperators.Equal, "201")],
    };

    private readonly FlowNode _end = FlowNode.Create(FlowNodeKind.End, "End", 600, 0);

    public FlowsViewModelRunTests() =>
        _call = FlowNode.Create(FlowNodeKind.Request, "Call", 200, 0) with { RequestId = _request.Id };

    // start -> call -> check (fails: status is 200) -fail-> end.
    private FlowDefinition Flow(string name = "flow") => new(
        Guid.NewGuid(),
        name,
        [],
        [_start, _call, _check, _end],
        [
            new FlowEdge(Guid.NewGuid(), _start.Id, FlowPorts.Out, _call.Id),
            new FlowEdge(Guid.NewGuid(), _call.Id, FlowPorts.Out, _check.Id),
            new FlowEdge(Guid.NewGuid(), _check.Id, FlowPorts.Fail, _end.Id),
        ]);

    private async Task<FlowsViewModel> LoadedAsync(FakeHttpTransport? transport = null, FakeScriptEngine? engine = null, FakeVariableScopeProvider? provider = null, params FlowDefinition[] flows)
    {
        IEnumerable<FlowDefinition> all = flows.Length == 0 ? [Flow()] : flows;
        foreach (var flow in all)
        {
            await _store.SaveAsync(flow, CancellationToken.None);
        }

        var vm = FlowsRig.Create(_store, _dialogs, _console, transport, engine, provider);
        vm.SetTree([CollectionNode.ForRequest(_request)]);
        await vm.EnsureLoadedAsync();
        return vm;
    }

    // A transport that holds the send until the token is canceled.
    private static FakeHttpTransport HeldOpen() => new(async (_, ct) =>
    {
        await Task.Delay(Timeout.Infinite, ct);
        throw new InvalidOperationException("unreachable");
    });

    [Fact]
    public async Task A_run_produces_the_rows_in_order_and_marks_nodes_and_taken_edges()
    {
        var vm = await LoadedAsync();

        await vm.RunCommand.ExecuteAsync(null);

        Assert.Equal(["Start", "Call", "Check", "End"], vm.Steps.Select(s => s.NodeName));
        Assert.Equal(["1", "2", "3", "4"], vm.Steps.Select(s => s.Index));
        Assert.Equal(["Passed", "Passed", "Failed", "Passed"], vm.Steps.Select(s => s.OutcomeText));
        Assert.Equal(["", "200", "", ""], vm.Steps.Select(s => s.StatusText));
        Assert.Equal(FlowTexts.PortLabel(FlowPorts.Fail), vm.Steps[2].PortText);
        Assert.Equal(FlowTexts.KindName(FlowNodeKind.Assert), vm.Steps[2].KindText);
        Assert.Single(vm.Steps[2].Tests);
        Assert.Equal(FlowNodeRunState.Failed, vm.Canvas.Nodes.Single(n => n.Id == _check.Id).RunState);
        Assert.Equal(FlowNodeRunState.Passed, vm.Canvas.Nodes.Single(n => n.Id == _call.Id).RunState);
        Assert.All(vm.Canvas.Edges, e => Assert.True(e.IsTaken));
        Assert.True(vm.HasResult);
        Assert.Equal(Strings.FlowsStatusCompleted, vm.StatusText);
        Assert.Equal($"4 steps · 1 request · 0 tests passed · 1 failed · {Yaapic.Core.Responses.ResponseText.FormatDuration(vm.Result!.Duration)}", vm.SummaryText);
        Assert.NotEmpty(_console.Lines);
    }

    [Fact]
    public async Task A_request_step_shows_its_response_and_opens_its_request()
    {
        var transport = new FakeHttpTransport((r, _) => Task.FromResult(SendResult.Success(new HttpResponseData(
            200, "OK", [new("Content-Type", "application/json"), new("X-Id", "7")], Encoding.UTF8.GetBytes("{\"a\":1}"), TimeSpan.FromMilliseconds(5), r.Url))));
        var vm = await LoadedAsync(transport);
        Guid? opened = null;
        vm.OpenRequestRequested += (_, id) => opened = id;

        await vm.RunCommand.ExecuteAsync(null);
        vm.SelectedStep = vm.Steps[1];

        var call = vm.Steps[1];
        Assert.True(call.HasResponse);
        Assert.Equal("GET http://h/a", call.RequestLine);
        Assert.Equal("200 OK · 7 B", call.ResponseStatusLine);
        Assert.Equal("{\n  \"a\": 1\n}", call.ResponseBody);
        Assert.Equal("json", call.ResponseLanguage);
        Assert.Equal(2, call.ResponseHeaders.Count);
        Assert.Equal(Strings.FlowsStepHeaders(2), call.ResponseHeadersTitle);
        Assert.Equal("", call.ResponseNote);
        Assert.False(vm.Steps[2].HasResponse);
        Assert.True(vm.OpenStepRequestCommand.CanExecute(null));
        vm.OpenStepRequestCommand.Execute(null);
        Assert.Equal(_request.Id, opened);
        vm.SelectedStep = vm.Steps[2];
        Assert.False(vm.OpenStepRequestCommand.CanExecute(null));
    }

    [Fact]
    public async Task A_run_lists_the_final_variables_with_secrets_masked()
    {
        var set = FlowNode.Create(FlowNodeKind.SetVariable, "Set", 200, 0) with
        {
            Assignments = [new FlowAssignment("id", FlowValueSources.Text, "42")],
        };
        var flow = new FlowDefinition(
            Guid.NewGuid(),
            "vars",
            [new KeyValueEntry("key", "hidden", IsSecret: true)],
            [_start, set],
            [new FlowEdge(Guid.NewGuid(), _start.Id, FlowPorts.Out, set.Id)]);
        var vm = await LoadedAsync(flows: flow);

        await vm.RunCommand.ExecuteAsync(null);

        Assert.Equal(
            [
                new FlowVariableRow("key", Yaapic.ViewModels.Editing.KeyValueRowViewModel.Mask, Strings.FlowsVariableInitial),
                new FlowVariableRow("id", "42", Strings.FlowsVariableSetBy("Set")),
            ],
            vm.Variables);
        Assert.True(vm.HasVariables);
        Assert.Equal($"{Strings.FlowsResultsVariables} (2)", vm.VariablesTitle);
        Assert.Equal("id = 42", vm.Variables[1].ToString());
    }

    [Fact]
    public async Task A_finished_run_leaves_the_canvas_finished_with_unvisited_nodes_not_reached()
    {
        var orphan = FlowNode.Create(FlowNodeKind.End, "Orphan", 600, 200);
        var flow = Flow() with { Nodes = [_start, _call, _check, _end, orphan] };
        var vm = await LoadedAsync(flows: flow);

        await vm.RunCommand.ExecuteAsync(null);

        Assert.Equal(FlowRunPhase.Finished, vm.Canvas.RunPhase);
        Assert.Equal(FlowNodeRunState.NotReached, vm.Canvas.Nodes.Single(n => n.Id == orphan.Id).RunState);
        Assert.Equal(FlowNodeRunState.Passed, vm.Canvas.Nodes.Single(n => n.Id == _call.Id).RunState);
    }

    [Fact]
    public async Task Run_is_disabled_by_a_validation_error()
    {
        var vm = await LoadedAsync();
        Assert.True(vm.RunCommand.CanExecute(null));

        vm.Canvas.Apply(vm.Canvas.Definition with { Nodes = [.. vm.Canvas.Definition.Nodes, FlowNode.Create(FlowNodeKind.Start, "Again", 0, 200)] });

        Assert.True(vm.Issues.HasErrors);
        Assert.False(vm.RunCommand.CanExecute(null));
    }

    [Fact]
    public async Task Running_an_unsaved_edit_runs_it_without_saving()
    {
        var vm = await LoadedAsync();
        var saves = _store.SaveCount;
        vm.Canvas.Apply(vm.Canvas.Definition with { Name = "edited", Edges = [.. vm.Canvas.Definition.Edges.Take(1)] });

        await vm.RunCommand.ExecuteAsync(null);

        Assert.Equal(["Start", "Call"], vm.Steps.Select(s => s.NodeName));
        Assert.Equal("edited", vm.Result!.FlowName);
        Assert.Equal(saves, _store.SaveCount);
        Assert.True(vm.IsDirty);
    }

    [Fact]
    public async Task Run_help_text_gives_the_reason_while_an_error_blocks_the_run()
    {
        var vm = await LoadedAsync();
        Assert.Equal(Strings.FlowsRunTip, vm.RunHelpText);

        vm.Canvas.Apply(vm.Canvas.Definition with { Nodes = [.. vm.Canvas.Definition.Nodes, FlowNode.Create(FlowNodeKind.Start, "Again", 0, 200)] });

        Assert.Equal(vm.Issues.RunBlockedText, vm.RunHelpText);
        Assert.NotEqual(Strings.FlowsRunTip, vm.RunHelpText);
    }

    [Fact]
    public async Task Selecting_a_node_after_a_run_selects_its_step_and_opens_the_results()
    {
        var vm = await LoadedAsync();
        await vm.RunCommand.ExecuteAsync(null);
        vm.IsResultsExpanded = false;
        vm.Filter = FlowStepFilter.Failed;

        vm.Canvas.Select(_call.Id);

        Assert.Equal(_call.Id, vm.SelectedStep?.Step.NodeId);
        Assert.True(vm.IsResultsExpanded);
        Assert.Equal(FlowStepFilter.All, vm.Filter);
        Assert.Equal(_call.Id, vm.Canvas.SelectedNode?.Id);
    }

    [Fact]
    public async Task Selecting_a_node_that_did_not_run_keeps_the_step_selection()
    {
        var orphan = FlowNode.Create(FlowNodeKind.End, "Orphan", 600, 200);
        var vm = await LoadedAsync(flows: Flow() with { Nodes = [_start, _call, _check, _end, orphan] });
        await vm.RunCommand.ExecuteAsync(null);
        vm.Canvas.Select(_call.Id);
        var selected = vm.SelectedStep;

        vm.Canvas.Select(orphan.Id);

        Assert.Same(selected, vm.SelectedStep);
    }

    [Fact]
    public async Task Stop_cancels_and_the_canvas_is_read_only_during_the_run()
    {
        var vm = await LoadedAsync(HeldOpen(), flows: [Flow("a"), Flow("b")]);
        Assert.False(vm.Canvas.IsReadOnly);

        var run = vm.RunCommand.ExecuteAsync(null);

        Assert.True(vm.IsRunning);
        Assert.True(vm.Canvas.IsReadOnly);
        Assert.False(vm.NewFlowCommand.CanExecute(null));
        Assert.False(vm.DuplicateCommand.CanExecute(null));
        Assert.False(vm.DeleteCommand.CanExecute(null));
        Assert.False(vm.ExportJsonCommand.CanExecute(null));
        Assert.False(await vm.SelectAsync(vm.Flows[1]));
        Assert.Equal(FlowNodeRunState.Running, vm.Canvas.Nodes.Single(n => n.Id == _call.Id).RunState);
        Assert.True(vm.StopCommand.CanExecute(null));

        vm.StopCommand.Execute(null);
        await run;

        Assert.False(vm.IsRunning);
        Assert.False(vm.Canvas.IsReadOnly);
        Assert.True(vm.NewFlowCommand.CanExecute(null));
        Assert.Equal(RunStatus.Canceled, vm.Result!.Status);
        Assert.Equal(Strings.FlowsStatusCanceled, vm.StatusText);
        Assert.Equal(["Start"], vm.Steps.Select(s => s.NodeName));
    }

    [Fact]
    public async Task The_failed_filter_keeps_failed_and_error_steps()
    {
        var vm = await LoadedAsync();
        await vm.RunCommand.ExecuteAsync(null);

        vm.Filter = FlowStepFilter.Failed;
        Assert.Equal(["Check"], vm.VisibleSteps.Select(s => s.NodeName));

        vm.Filter = FlowStepFilter.All;
        Assert.Equal(4, vm.VisibleSteps.Count);
    }

    [Fact]
    public async Task Selecting_a_row_selects_its_node()
    {
        var vm = await LoadedAsync();
        await vm.RunCommand.ExecuteAsync(null);

        vm.SelectedStep = vm.Steps[2];

        Assert.Equal(_check.Id, vm.Canvas.SelectedNode!.Id);
    }

    [Fact]
    public async Task Results_panel_is_expanded_by_default_survives_a_run_and_toggles()
    {
        var vm = await LoadedAsync();
        Assert.True(vm.IsResultsExpanded);
        Assert.Equal(Strings.FlowsResultsHide, vm.ToggleResultsText);

        vm.ToggleResultsCommand.Execute(null);
        await vm.RunCommand.ExecuteAsync(null);

        Assert.False(vm.IsResultsExpanded);
        Assert.Equal("Show results", vm.ToggleResultsText);
        vm.ToggleResultsCommand.Execute(null);
        Assert.Equal("Hide results", vm.ToggleResultsText);
    }

    [Fact]
    public async Task Selecting_a_row_reveals_its_node_at_a_readable_zoom()
    {
        var vm = await LoadedAsync();
        vm.Canvas.SetViewportSize(100, 60);
        await vm.RunCommand.ExecuteAsync(null);
        Assert.True(vm.Canvas.Zoom < FlowCanvasViewModel.RevealZoom);

        vm.SelectedStep = vm.Steps[2];

        Assert.Equal(1, vm.Canvas.Zoom);
    }

    [Fact]
    public async Task Both_exports_go_through_the_save_dialog_with_the_suggested_names()
    {
        var vm = await LoadedAsync();
        Assert.False(vm.ExportJsonCommand.CanExecute(null));
        await vm.RunCommand.ExecuteAsync(null);
        var result = vm.Result!;

        await vm.ExportJsonCommand.ExecuteAsync(null);
        await vm.ExportJUnitCommand.ExecuteAsync(null);

        var (jsonName, json) = _dialogs.SavedFiles[0];
        Assert.Equal(FlowReportJson.SuggestedFileName(result), jsonName);
        using (var doc = JsonDocument.Parse(json))
        {
            Assert.Equal("yaapic-flow-run/1", doc.RootElement.GetProperty("schema").GetString());
        }

        var (xmlName, xml) = _dialogs.SavedFiles[1];
        Assert.Equal(FlowReportJUnit.SuggestedFileName(result), xmlName);
        Assert.NotEmpty(XDocument.Parse(Encoding.UTF8.GetString(xml)).Descendants("testcase"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Keep_variable_values_decides_whether_an_environment_change_is_persisted(bool keep)
    {
        var script = FlowNode.Create(FlowNodeKind.Script, "Set", 200, 0) with { Script = new ScriptBlock(ScriptLanguage.JavaScript, "x();") };
        var flow = new FlowDefinition(Guid.NewGuid(), "vars", [], [_start, script], [new FlowEdge(Guid.NewGuid(), _start.Id, FlowPorts.Out, script.Id)]);
        var engine = new FakeScriptEngine(i =>
        {
            i.Host.SetVariable(ScriptScope.Environment, "token", "abc");
            return new ScriptRunResult(i.Phase, i.Origin, i.Block.Language, ScriptRunStatus.Succeeded, null, [], [], TimeSpan.Zero);
        });
        var provider = new FakeVariableScopeProvider { Scopes = new VariableScopes(new EnvironmentDefinition(Guid.NewGuid(), "e", []), [], []) };
        var vm = await LoadedAsync(engine: engine, provider: provider, flows: flow);

        vm.KeepVariableValues = keep;
        await vm.RunCommand.ExecuteAsync(null);

        Assert.Equal(RunStatus.Completed, vm.Result!.Status);
        Assert.Equal(keep, provider.AppliedBatches.Count > 0);
    }

    [Fact]
    public async Task Selecting_another_flow_clears_the_results()
    {
        var vm = await LoadedAsync(flows: [Flow("a"), Flow("b")]);
        await vm.RunCommand.ExecuteAsync(null);
        Assert.True(vm.HasResult);

        Assert.True(await vm.SelectAsync(vm.Flows[1]));

        Assert.False(vm.HasResult);
        Assert.Empty(vm.Steps);
        Assert.Empty(vm.VisibleSteps);
        Assert.Equal("", vm.StatusText);
        Assert.All(vm.Canvas.Edges, e => Assert.False(e.IsTaken));
    }
}
