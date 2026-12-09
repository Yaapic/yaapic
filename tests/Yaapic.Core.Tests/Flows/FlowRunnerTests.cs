using System.Text;
using Yaapic.Core.Flows;
using Yaapic.Core.Http;
using Yaapic.Core.Runner;
using Yaapic.Core.Scripting;
using Yaapic.Core.Secrets;
using Yaapic.Core.Variables;
using Yaapic.Domain.Collections;
using Yaapic.Domain.Environments;
using Yaapic.Domain.Flows;
using Yaapic.Domain.Http;
using Yaapic.Domain.Scripting;
using Yaapic.Localization;
using Yaapic.TestDoubles;

namespace Yaapic.Core.Tests.Flows;

public class FlowRunnerTests
{
    private static readonly ScriptBlock Code = new(ScriptLanguage.JavaScript, "x();");

    private sealed class FakeScopes : IRunScopeSource
    {
        public VariableScopes GetScopes(Guid requestId) => new(new EnvironmentDefinition(Guid.NewGuid(), "e", []), [], []);

        public IReadOnlyList<VariableScopeKind> GetWritableScopes(Guid requestId) => [VariableScopeKind.Environment];

        public Task<IReadOnlyList<string>> PersistAsync(Guid requestId, IReadOnlyList<VariableChange> changes, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<string>>([]);
    }

    private sealed class SyncProgress(List<FlowRunProgress> sink) : IProgress<FlowRunProgress>
    {
        public void Report(FlowRunProgress value) => sink.Add(value);
    }

    // Builds a flow and the requests its nodes point to; the start node is created first.
    private sealed class Graph
    {
        private readonly List<FlowNode> _nodes = [];
        private readonly List<FlowEdge> _edges = [];

        public Graph() => Start = Add(FlowNodeKind.Start, "start");

        public FlowNode Start { get; }

        public List<KeyValueEntry> Variables { get; } = [];

        public List<CollectionNode> Requests { get; } = [];

        public FlowNode Add(FlowNodeKind kind, string name, Func<FlowNode, FlowNode>? set = null)
        {
            FlowNode node = FlowNode.Create(kind, name, 0, 0);
            node = set?.Invoke(node) ?? node;
            _nodes.Add(node);
            return node;
        }

        public FlowNode Request(string name, string url, ScriptSet? scripts = null, RequestProtocol protocol = RequestProtocol.Http)
        {
            HttpRequestDefinition request = HttpRequestDefinition.Create(name, protocol) with { Url = url, Scripts = scripts ?? ScriptSet.Empty };
            Requests.Add(CollectionNode.ForRequest(request));
            return Add(FlowNodeKind.Request, name, n => n with { RequestId = request.Id });
        }

        public Graph Link(FlowNode from, string port, FlowNode to)
        {
            _edges.Add(new FlowEdge(Guid.NewGuid(), from.Id, port, to.Id));
            return this;
        }

        public FlowDefinition Build() => new(Guid.NewGuid(), "flow", Variables, _nodes, _edges);
    }

    private sealed class Rig
    {
        public Rig(
            Graph graph,
            Func<ScriptInvocation, ScriptRunResult>? reply = null,
            Func<ResolvedRequest, CancellationToken, Task<SendResult>>? send = null,
            ISecretRedactor? redactor = null)
        {
            Transport = new FakeHttpTransport(send ?? ((_, _) => Task.FromResult(SendResult.Success(Response(200)))));
            ScriptEngineRegistry registry = new();
            registry.Add(new FakeScriptEngine(reply ?? (i => ScriptRunResult.Skipped(i.Phase, i.Origin, i.Block.Language))));
            FakeScopes scopes = new();
            var sender = new RequestSender(Transport);
            Runner = new FlowRunner(
                new RunStepExecutor(new ScriptedRequestSender(sender, registry, Time), new FakeScriptChainProvider(), scopes),
                new FlowScriptRunner(sender, registry, Time, scopes, redactor),
                new TreeFlowRequestResolver(graph.Requests),
                Time);
        }

        public FakeHttpTransport Transport { get; }

        public ManualTimeProvider Time { get; } = new(DateTimeOffset.UnixEpoch);

        public FlowRunner Runner { get; }

        public string[] Sent => [.. Transport.Requests.Select(r => r.Url)];

        public Task<FlowRunResult> RunAsync(Graph graph, IProgress<FlowRunProgress>? progress = null, CancellationToken? ct = null, bool keepDetails = false) =>
            Runner.RunAsync(graph.Build(), new FlowRunOptions(PersistVariables: false, KeepDetails: keepDetails), progress, ct ?? TestContext.Current.CancellationToken);
    }

    private static HttpResponseData Response(int status, string body = "") =>
        new(status, "", [new("Content-Type", "application/json")], Encoding.UTF8.GetBytes(body), TimeSpan.FromMilliseconds(5), "http://a/");

    private static Func<ResolvedRequest, CancellationToken, Task<SendResult>> Reply(int status, string body = "") =>
        (_, _) => Task.FromResult(SendResult.Success(Response(status, body)));

    private static FlowCheck StatusIs(string code) => new(FlowValueSources.Status, "", FlowOperators.Equal, code);

    private static FlowNode Text(FlowNode node, string array, string item) =>
        node with { ForEach = new FlowForEach(FlowValueSources.Text, array, item) };

    [Theory]
    [InlineData(200, FlowPorts.Pass, FlowStepOutcome.Passed)]
    [InlineData(500, FlowPorts.Fail, FlowStepOutcome.Failed)]
    public async Task Start_request_assert_takes_the_pass_or_fail_port(int status, string port, FlowStepOutcome outcome)
    {
        Graph g = new();
        FlowNode request = g.Request("get", "http://h/a");
        FlowNode assert = g.Add(FlowNodeKind.Assert, "check", n => n with { Checks = [StatusIs("200")] });
        FlowNode onFail = g.Request("fail", "http://h/fail");
        g.Link(g.Start, FlowPorts.Out, request).Link(request, FlowPorts.Out, assert).Link(assert, FlowPorts.Fail, onFail);
        var rig = new Rig(g, send: Reply(status));

        var result = await rig.RunAsync(g);

        Assert.Equal(RunStatus.Completed, result.Status);
        Assert.Equal([FlowNodeKind.Start, FlowNodeKind.Request, FlowNodeKind.Assert], result.Steps.Take(3).Select(s => s.Kind));
        Assert.Equal([0, 1, 2], result.Steps.Take(3).Select(s => s.Index));
        Assert.Equal(status, result.Steps[1].Request!.StatusCode);
        FlowStepResult check = result.Steps[2];
        Assert.Equal(port, check.Port);
        Assert.Equal(outcome, check.Outcome);
        var test = Assert.Single(check.Tests);
        Assert.Equal(FlowValueReader.CheckLabel(StatusIs("200")), test.Name);
        if (status == 500)
        {
            Assert.Equal(Strings.FlowAssertFailed(FlowOperators.Equal, "200", "500"), test.Message);
            Assert.Equal(["http://h/a", "http://h/fail"], rig.Sent);
        }
        else
        {
            Assert.Equal(["http://h/a"], rig.Sent);
        }
    }

    [Fact]
    public async Task A_request_error_goes_to_the_error_port()
    {
        Graph g = new();
        FlowNode request = g.Request("get", "http://h/a");
        FlowNode onError = g.Add(FlowNodeKind.Condition, "seen");
        g.Link(g.Start, FlowPorts.Out, request).Link(request, FlowPorts.Error, onError);
        var rig = new Rig(g, send: (_, _) => Task.FromResult(SendResult.Fail(SendFailureKind.ConnectionFailed, "refused")));

        var result = await rig.RunAsync(g);

        Assert.Equal(RunStatus.Completed, result.Status);
        Assert.Equal(FlowStepOutcome.Error, result.Steps[1].Outcome);
        Assert.Equal(FlowPorts.Error, result.Steps[1].Port);
        Assert.Equal("refused", result.Steps[1].Error);
        Assert.Equal("seen", result.Steps[2].NodeName);
    }

    [Fact]
    public async Task An_unrouted_request_error_fails_the_run()
    {
        Graph g = new();
        FlowNode request = g.Request("get", "http://h/a");
        g.Link(g.Start, FlowPorts.Out, request);
        var rig = new Rig(g, send: (_, _) => Task.FromResult(SendResult.Fail(SendFailureKind.ConnectionFailed, "refused")));

        var result = await rig.RunAsync(g);

        Assert.Equal(RunStatus.Failed, result.Status);
        Assert.Equal(Strings.FlowNodeFailed("get", "refused"), result.Error);
        Assert.Null(result.Steps[1].Port);
    }

    [Fact]
    public async Task A_missing_request_is_a_node_error()
    {
        Graph g = new();
        FlowNode request = g.Add(FlowNodeKind.Request, "gone", n => n with { RequestId = Guid.NewGuid() });
        g.Link(g.Start, FlowPorts.Out, request);
        var rig = new Rig(g);

        var result = await rig.RunAsync(g);

        Assert.Equal(RunStatus.Failed, result.Status);
        Assert.Equal(Strings.FlowNodeFailed("gone", Strings.FlowRequestMissing("gone")), result.Error);
        Assert.Empty(rig.Sent);
    }

    [Theory]
    [InlineData(200, "http://h/ok")]
    [InlineData(404, "http://h/nf")]
    public async Task A_condition_branches_on_the_status(int status, string expected)
    {
        Graph g = new();
        FlowNode request = g.Request("get", "http://h/a");
        FlowNode condition = g.Add(FlowNodeKind.Condition, "ok?", n => n with { Checks = [StatusIs("200")] });
        FlowNode ok = g.Request("ok", "http://h/ok");
        FlowNode notFound = g.Request("nf", "http://h/nf");
        g.Link(g.Start, FlowPorts.Out, request).Link(request, FlowPorts.Out, condition)
            .Link(condition, FlowPorts.True, ok).Link(condition, FlowPorts.False, notFound);
        var rig = new Rig(g, send: (r, _) => Task.FromResult(SendResult.Success(Response(r.Url == "http://h/a" ? status : 200))));

        var result = await rig.RunAsync(g);

        Assert.Equal(["http://h/a", expected], rig.Sent);
        Assert.Equal(status == 200 ? FlowPorts.True : FlowPorts.False, result.Steps[2].Port);
    }

    [Fact]
    public async Task Fan_out_runs_targets_in_file_order_and_a_node_reached_twice_runs_twice()
    {
        Graph g = new();
        FlowNode b = g.Request("b", "http://h/b");
        FlowNode a = g.Request("a", "http://h/a");
        FlowNode c = g.Request("c", "http://h/c");
        g.Link(g.Start, FlowPorts.Out, b).Link(g.Start, FlowPorts.Out, a).Link(a, FlowPorts.Out, c).Link(b, FlowPorts.Out, c);
        var rig = new Rig(g);

        var result = await rig.RunAsync(g);

        Assert.Equal(["http://h/b", "http://h/c", "http://h/a", "http://h/c"], rig.Sent);
        Assert.Equal(5, result.Steps.Count);
    }

    [Fact]
    public async Task For_each_runs_the_item_branch_per_item_in_order_then_done_once()
    {
        Graph g = new();
        FlowNode list = g.Request("list", "http://h/list");
        FlowNode loop = g.Add(FlowNodeKind.ForEach, "loop");
        FlowNode each = g.Request("each", "http://h/{{item}}/{{itemIndex}}");
        FlowNode done = g.Request("done", "http://h/done");
        g.Link(g.Start, FlowPorts.Out, list).Link(list, FlowPorts.Out, loop).Link(loop, FlowPorts.Item, each).Link(loop, FlowPorts.Done, done);
        var rig = new Rig(g, send: (r, _) => Task.FromResult(SendResult.Success(Response(200, r.Url == "http://h/list" ? "[1,\"x\",true]" : ""))));

        var result = await rig.RunAsync(g);

        Assert.Equal(RunStatus.Completed, result.Status);
        Assert.Equal(["http://h/list", "http://h/1/0", "http://h/x/1", "http://h/true/2", "http://h/done"], rig.Sent);
        Assert.Equal(FlowPorts.Item, result.Steps[2].Port);
        Assert.Contains("item", result.VariableNames);
        Assert.Contains("itemIndex", result.VariableNames);
    }

    [Fact]
    public async Task Nested_for_each_loops_run_inner_items_per_outer_item()
    {
        Graph g = new();
        FlowNode outer = g.Add(FlowNodeKind.ForEach, "outer", n => Text(n, "[\"a\",\"b\"]", "o"));
        FlowNode inner = g.Add(FlowNodeKind.ForEach, "inner", n => Text(n, "[1,2]", "i"));
        FlowNode each = g.Request("each", "http://h/{{o}}{{i}}");
        g.Link(g.Start, FlowPorts.Out, outer).Link(outer, FlowPorts.Item, inner).Link(inner, FlowPorts.Item, each);
        var rig = new Rig(g);

        await rig.RunAsync(g);

        Assert.Equal(["http://h/a1", "http://h/a2", "http://h/b1", "http://h/b2"], rig.Sent);
    }

    [Fact]
    public async Task An_empty_array_goes_to_done()
    {
        Graph g = new();
        FlowNode loop = g.Add(FlowNodeKind.ForEach, "loop", n => Text(n, "[]", "item"));
        g.Link(g.Start, FlowPorts.Out, loop).Link(loop, FlowPorts.Item, g.Request("each", "http://h/each")).Link(loop, FlowPorts.Done, g.Request("done", "http://h/done"));
        var rig = new Rig(g);

        var result = await rig.RunAsync(g);

        Assert.Equal(["http://h/done"], rig.Sent);
        Assert.Equal(FlowPorts.Done, result.Steps[1].Port);
    }

    [Fact]
    public async Task A_non_array_source_is_a_node_error()
    {
        Graph g = new();
        FlowNode loop = g.Add(FlowNodeKind.ForEach, "loop", n => Text(n, "{}", "item"));
        g.Link(g.Start, FlowPorts.Out, loop);
        var rig = new Rig(g);

        var result = await rig.RunAsync(g);

        Assert.Equal(RunStatus.Failed, result.Status);
        Assert.Equal(Strings.FlowNodeFailed("loop", Strings.FlowForEachNotArray), result.Error);
        Assert.Equal(FlowStepOutcome.Error, result.Steps[1].Outcome);
    }

    [Fact]
    public async Task Set_variable_feeds_the_next_request_url()
    {
        Graph g = new();
        FlowNode set = g.Add(FlowNodeKind.SetVariable, "set", n => n with { Assignments = [new FlowAssignment("id", FlowValueSources.Text, "42")] });
        g.Link(g.Start, FlowPorts.Out, set).Link(set, FlowPorts.Out, g.Request("get", "http://h/{{id}}"));
        var rig = new Rig(g);

        var result = await rig.RunAsync(g);

        Assert.Equal(["http://h/42"], rig.Sent);
        Assert.Equal(["id"], result.VariableNames);
    }

    [Fact]
    public async Task Names_typed_with_braces_or_spaces_are_stored_under_the_bare_name()
    {
        Graph g = new();
        FlowNode set = g.Add(FlowNodeKind.SetVariable, "set", n => n with
        {
            Assignments = [new FlowAssignment(" {{id}} ", FlowValueSources.Text, "42"), new FlowAssignment("copy ", FlowValueSources.Variable, "{{ id }}")],
        });
        g.Link(g.Start, FlowPorts.Out, set).Link(set, FlowPorts.Out, g.Request("get", "http://h/{{id}}/{{copy}}"));
        var rig = new Rig(g);

        var result = await rig.RunAsync(g);

        Assert.Equal(["http://h/42/42"], rig.Sent);
        Assert.Equal(["id", "copy"], result.VariableNames);
    }

    [Fact]
    public async Task A_missing_value_clears_the_variable_with_a_warning()
    {
        Graph g = new();
        g.Variables.Add(new KeyValueEntry("id", "1"));
        g.Variables.Add(new KeyValueEntry("off", "x", Enabled: false));
        FlowNode set = g.Add(FlowNodeKind.SetVariable, "set", n => n with { Assignments = [new FlowAssignment("id", FlowValueSources.Variable, "nope")] });
        g.Link(g.Start, FlowPorts.Out, set);
        var rig = new Rig(g);

        var result = await rig.RunAsync(g);

        Assert.Empty(result.VariableNames);
        var warning = Assert.Single(result.Steps[1].Console);
        Assert.Equal(ConsoleLevel.Warn, warning.Level);
        Assert.Equal(Strings.FlowVariableCleared("id"), warning.Message);
    }

    [Fact]
    public async Task Details_are_kept_only_when_asked()
    {
        Graph g = new();
        FlowNode request = g.Request("get", "http://h/a");
        FlowNode set = g.Add(FlowNodeKind.SetVariable, "set", n => n with { Assignments = [new FlowAssignment("id", FlowValueSources.Text, "42")] });
        g.Link(g.Start, FlowPorts.Out, request).Link(request, FlowPorts.Out, set);

        var plain = await new Rig(g, send: Reply(200, "{\"a\":1}")).RunAsync(g);
        var kept = await new Rig(g, send: Reply(200, "{\"a\":1}")).RunAsync(g, keepDetails: true);

        Assert.Null(plain.Steps[1].Response);
        Assert.Empty(plain.Variables);
        Assert.Equal("{\"a\":1}", Encoding.UTF8.GetString(kept.Steps[1].Response!.Body));
        Assert.False(kept.Steps[1].IsResponseTruncated);
        Assert.Null(kept.Steps[2].Response);
        Assert.Equal([new FlowVariableValue("id", "42", false, "set")], kept.Variables);
    }

    [Fact]
    public async Task A_kept_response_body_is_cut_and_the_run_budget_drops_later_ones()
    {
        Graph g = new();
        FlowNode loop = g.Add(FlowNodeKind.ForEach, "loop", n => Text(n, "[1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,22,23,24,25,26,27,28,29,30,31,32,33,34,35,36,37,38,39,40,41,42,43,44,45,46,47,48,49,50,51,52,53,54,55,56,57,58,59,60,61,62,63,64,65,66,67,68,69,70]", "i"));
        FlowNode request = g.Request("get", "http://h/a");
        g.Link(g.Start, FlowPorts.Out, loop).Link(loop, FlowPorts.Item, request);
        string big = new('x', FlowLimits.MaxKeptResponseBytes + 10);
        var rig = new Rig(g, send: Reply(200, big));

        var result = await rig.RunAsync(g, keepDetails: true);

        var requests = result.Steps.Where(s => s.Kind == FlowNodeKind.Request).ToList();
        Assert.Equal(70, requests.Count);
        Assert.Equal(FlowLimits.MaxKeptResponseBytes, requests[0].Response!.Body.Length);
        Assert.True(requests[0].IsResponseTruncated);
        int kept = FlowLimits.MaxKeptResponseBytesPerRun / FlowLimits.MaxKeptResponseBytes;
        Assert.All(requests.Take(kept), s => Assert.NotNull(s.Response));
        Assert.All(requests.Skip(kept), s => Assert.Null(s.Response));
    }

    [Fact]
    public async Task Kept_variable_values_name_their_setter_and_mask_vault_values()
    {
        Graph g = new();
        g.Variables.Add(new KeyValueEntry("base", "http://h"));
        g.Variables.Add(new KeyValueEntry("key", "k", IsSecret: true));
        FlowNode set = g.Add(FlowNodeKind.SetVariable, "set", n => n with { Assignments = [new FlowAssignment("token", FlowValueSources.Text, "Bearer s3cret-value")] });
        FlowNode loop = g.Add(FlowNodeKind.ForEach, "loop", n => Text(n, "[\"a\"]", "item"));
        g.Link(g.Start, FlowPorts.Out, set).Link(set, FlowPorts.Out, loop);
        var rig = new Rig(g, redactor: new FixedSecretRedactor(["s3cret-value"]));

        var result = await rig.RunAsync(g, keepDetails: true);

        Assert.Equal(
            [
                new FlowVariableValue("base", "http://h", false, null),
                new FlowVariableValue("key", "k", true, null),
                new FlowVariableValue("token", "Bearer ••••", false, "set"),
                new FlowVariableValue("item", "a", false, "loop"),
                new FlowVariableValue("itemIndex", "0", false, "loop"),
            ],
            result.Variables);
    }

    [Fact]
    public async Task A_request_script_local_set_becomes_a_flow_variable()
    {
        Graph g = new();
        FlowNode login = g.Request("login", "http://h/login", ScriptSet.Empty with { PostResponse = Code });
        g.Link(g.Start, FlowPorts.Out, login).Link(login, FlowPorts.Out, g.Request("me", "http://h/{{token}}"));
        var rig = new Rig(g, i =>
        {
            i.Host.SetVariable(ScriptScope.Layered, "token", "abc");
            return ScriptRunResult.Skipped(i.Phase, i.Origin, i.Block.Language);
        });

        var result = await rig.RunAsync(g);

        Assert.Equal(["http://h/login", "http://h/abc"], rig.Sent);
        Assert.Equal(["token"], result.VariableNames);
    }

    [Fact]
    public async Task A_script_node_sees_the_response_and_its_error_goes_to_the_error_port()
    {
        Graph g = new();
        FlowNode request = g.Request("get", "http://h/a");
        FlowNode script = g.Add(FlowNodeKind.Script, "script", n => n with { Script = Code });
        FlowNode onError = g.Request("err", "http://h/err");
        g.Link(g.Start, FlowPorts.Out, request).Link(request, FlowPorts.Out, script).Link(script, FlowPorts.Error, onError);
        int? seen = null;
        var rig = new Rig(g, i =>
        {
            seen = i.Host.Response?.Code;
            return new ScriptRunResult(i.Phase, i.Origin, i.Block.Language, ScriptRunStatus.Failed, new ScriptError("boom"), [], [], TimeSpan.Zero);
        }, Reply(201, "{}"));

        var result = await rig.RunAsync(g);

        Assert.Equal(201, seen);
        Assert.Equal(FlowStepOutcome.Error, result.Steps[2].Outcome);
        Assert.Equal("boom", result.Steps[2].Error);
        Assert.Equal(["http://h/a", "http://h/err"], rig.Sent);
    }

    [Fact]
    public async Task End_stops_pending_branches()
    {
        Graph g = new();
        FlowNode end = g.Add(FlowNodeKind.End, "end");
        g.Link(g.Start, FlowPorts.Out, end).Link(g.Start, FlowPorts.Out, g.Request("later", "http://h/later"));
        var rig = new Rig(g);

        var result = await rig.RunAsync(g);

        Assert.Equal(RunStatus.Completed, result.Status);
        Assert.Empty(rig.Sent);
        Assert.Equal([FlowNodeKind.Start, FlowNodeKind.End], result.Steps.Select(s => s.Kind));
    }

    [Fact]
    public async Task A_cycle_hits_the_step_guard()
    {
        Graph g = new();
        FlowNode loop = g.Add(FlowNodeKind.SetVariable, "loop");
        g.Link(g.Start, FlowPorts.Out, loop).Link(loop, FlowPorts.Out, loop);
        var rig = new Rig(g);

        var result = await rig.RunAsync(g);

        Assert.Equal(RunStatus.Failed, result.Status);
        Assert.Equal(Strings.FlowStepGuard, result.Error);
        Assert.Equal(FlowLimits.MaxSteps, result.Steps.Count);
    }

    [Fact]
    public async Task Delay_waits_on_the_clock()
    {
        Graph g = new();
        FlowNode delay = g.Add(FlowNodeKind.Delay, "wait", n => n with { DelayMs = 1000 });
        g.Link(g.Start, FlowPorts.Out, delay).Link(delay, FlowPorts.Out, g.Request("get", "http://h/a"));
        var rig = new Rig(g);
        var ct = TestContext.Current.CancellationToken;

        var run = rig.RunAsync(g);
        await rig.Time.WaitForPendingTimersAsync(1, ct);
        rig.Time.Advance(TimeSpan.FromMilliseconds(999));
        Assert.Empty(rig.Sent);
        rig.Time.Advance(TimeSpan.FromMilliseconds(1));
        var result = await run;

        Assert.Equal(RunStatus.Completed, result.Status);
        Assert.Equal(["http://h/a"], rig.Sent);
        Assert.Equal(TimeSpan.FromSeconds(1), result.Steps[1].Duration);
    }

    [Fact]
    public async Task Cancelling_a_delay_cancels_the_run()
    {
        Graph g = new();
        FlowNode delay = g.Add(FlowNodeKind.Delay, "wait", n => n with { DelayMs = 1000 });
        g.Link(g.Start, FlowPorts.Out, delay);
        var rig = new Rig(g);
        using CancellationTokenSource cts = new();

        var run = rig.RunAsync(g, ct: cts.Token);
        await rig.Time.WaitForPendingTimersAsync(1, TestContext.Current.CancellationToken);
        await cts.CancelAsync();
        var result = await run;

        Assert.Equal(RunStatus.Canceled, result.Status);
        Assert.Equal([FlowNodeKind.Start], result.Steps.Select(s => s.Kind));
    }

    [Fact]
    public async Task Cancelling_during_a_request_keeps_the_earlier_steps()
    {
        Graph g = new();
        FlowNode first = g.Request("first", "http://h/1");
        FlowNode second = g.Request("second", "http://h/2");
        g.Link(g.Start, FlowPorts.Out, first).Link(first, FlowPorts.Out, second).Link(second, FlowPorts.Out, g.Request("third", "http://h/3"));
        using CancellationTokenSource cts = new();
        var rig = new Rig(g, send: (r, _) =>
        {
            if (r.Url == "http://h/2")
            {
                cts.Cancel();
                return Task.FromResult(SendResult.Fail(SendFailureKind.Canceled, "canceled"));
            }

            return Task.FromResult(SendResult.Success(Response(200)));
        });

        var result = await rig.RunAsync(g, ct: cts.Token);

        Assert.Equal(RunStatus.Canceled, result.Status);
        Assert.Equal(["start", "first"], result.Steps.Select(s => s.NodeName));
        Assert.Equal(["http://h/1", "http://h/2"], rig.Sent);
    }

    [Fact]
    public async Task A_protocol_request_is_skipped_and_the_flow_goes_on()
    {
        Graph g = new();
        FlowNode ws = g.Request("ws", "ws://h/", protocol: RequestProtocol.WebSocket);
        g.Link(g.Start, FlowPorts.Out, ws).Link(ws, FlowPorts.Out, g.Request("next", "http://h/next"));
        var rig = new Rig(g);

        var result = await rig.RunAsync(g);

        Assert.Equal(FlowStepOutcome.Skipped, result.Steps[1].Outcome);
        Assert.Equal(FlowPorts.Out, result.Steps[1].Port);
        Assert.Equal(["http://h/next"], rig.Sent);
    }

    [Fact]
    public async Task Progress_reports_the_start_and_end_of_each_node()
    {
        Graph g = new();
        FlowNode request = g.Request("get", "http://h/a");
        g.Link(g.Start, FlowPorts.Out, request);
        var rig = new Rig(g);
        List<FlowRunProgress> seen = [];

        await rig.RunAsync(g, new SyncProgress(seen));

        Assert.Equal([g.Start.Id, null, request.Id, null], seen.Select(p => p.RunningNodeId));
        Assert.Equal([null, "start", null, "get"], seen.Select(p => p.Step?.NodeName));
        Assert.Equal([0, 1, 1, 2], seen.Select(p => p.StepCount));
    }

    [Fact]
    public async Task A_validation_error_throws()
    {
        Graph g = new();
        g.Add(FlowNodeKind.Start, "second start");
        var rig = new Rig(g);

        var ex = await Assert.ThrowsAsync<ArgumentException>(() => rig.RunAsync(g));

        Assert.StartsWith(FlowIssueCodes.SeveralStarts, ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void The_tree_resolver_indexes_folders_with_their_path_and_unfiled_requests()
    {
        HttpRequestDefinition filed = HttpRequestDefinition.Create("filed");
        HttpRequestDefinition unfiled = HttpRequestDefinition.Create("unfiled");
        CollectionNode sub = CollectionNode.ForFolder(FolderDefinition.Create("sub"), [CollectionNode.ForRequest(filed)]);
        CollectionNode root = CollectionNode.ForFolder(FolderDefinition.Create("api"), [sub]);

        var resolver = new TreeFlowRequestResolver([root, CollectionNode.ForRequest(unfiled)]);

        Assert.Equal("api/sub", resolver.Find(filed.Id)!.Path);
        Assert.Equal("", resolver.Find(unfiled.Id)!.Path);
        Assert.Null(resolver.Find(Guid.NewGuid()));
    }
}
