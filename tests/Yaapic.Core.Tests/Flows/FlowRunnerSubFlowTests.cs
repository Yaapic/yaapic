using System.Text;
using Yaapic.Core.Flows;
using Yaapic.Core.Http;
using Yaapic.Core.Runner;
using Yaapic.Core.Scripting;
using Yaapic.Core.Variables;
using Yaapic.Domain.Collections;
using Yaapic.Domain.Environments;
using Yaapic.Domain.Flows;
using Yaapic.Domain.Http;
using Yaapic.Domain.Scripting;
using Yaapic.Localization;
using Yaapic.TestDoubles;

namespace Yaapic.Core.Tests.Flows;

public class FlowRunnerSubFlowTests
{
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

    // Builds one flow; the requests of every graph go into the shared list.
    private sealed class Graph
    {
        private readonly List<FlowNode> _nodes = [];
        private readonly List<FlowEdge> _edges = [];
        private readonly List<CollectionNode> _requests;

        public Graph(List<CollectionNode> requests, string name = "flow")
        {
            _requests = requests;
            Name = name;
            Start = Add(FlowNodeKind.Start, "start");
        }

        public Guid Id { get; } = Guid.NewGuid();

        public string Name { get; }

        public FlowNode Start { get; }

        public List<KeyValueEntry> Variables { get; } = [];

        public List<FlowInput> Inputs { get; } = [];

        public List<FlowOutput> Outputs { get; } = [];

        public FlowNode Add(FlowNodeKind kind, string name, Func<FlowNode, FlowNode>? set = null)
        {
            FlowNode node = FlowNode.Create(kind, name, 0, 0);
            node = set?.Invoke(node) ?? node;
            _nodes.Add(node);
            return node;
        }

        public FlowNode Request(string name, string url)
        {
            HttpRequestDefinition request = HttpRequestDefinition.Create(name) with { Url = url };
            _requests.Add(CollectionNode.ForRequest(request));
            return Add(FlowNodeKind.Request, name, n => n with { RequestId = request.Id });
        }

        public FlowNode Call(Graph child, string name = "sub", Func<FlowNode, FlowNode>? set = null) =>
            Add(FlowNodeKind.Flow, name, n => set?.Invoke(n with { FlowId = child.Id }) ?? n with { FlowId = child.Id });

        public Graph Link(FlowNode from, string port, FlowNode to)
        {
            _edges.Add(new FlowEdge(Guid.NewGuid(), from.Id, port, to.Id));
            return this;
        }

        public FlowDefinition Build() => new(Id, Name, Variables, _nodes, _edges) { Inputs = Inputs, Outputs = Outputs };
    }

    private sealed class Rig
    {
        public Rig(Func<ResolvedRequest, CancellationToken, Task<SendResult>>? send = null)
        {
            Transport = new FakeHttpTransport(send ?? ((_, _) => Task.FromResult(SendResult.Success(Response(200)))));
            ScriptEngineRegistry registry = new();
            registry.Add(new FakeScriptEngine(i => ScriptRunResult.Skipped(i.Phase, i.Origin, i.Block.Language)));
            FakeScopes scopes = new();
            var sender = new RequestSender(Transport);
            Runner = new FlowRunner(
                new RunStepExecutor(new ScriptedRequestSender(sender, registry, Time), new FakeScriptChainProvider(), scopes),
                new FlowScriptRunner(sender, registry, Time, scopes),
                new LazyResolver(Requests),
                Time);
        }

        public List<CollectionNode> Requests { get; } = [];

        public FakeHttpTransport Transport { get; }

        public ManualTimeProvider Time { get; } = new(DateTimeOffset.UnixEpoch);

        public FlowRunner Runner { get; }

        public string[] Sent => [.. Transport.Requests.Select(r => r.Url)];

        public Graph Graph(string name = "flow") => new(Requests, name);

        public Task<FlowRunResult> RunAsync(Graph root, IEnumerable<Graph> others, IProgress<FlowRunProgress>? progress = null, CancellationToken? ct = null) =>
            Runner.RunAsync(
                root.Build(),
                new FlowRunOptions(PersistVariables: false, Flows: new ListFlowResolver([root.Build(), .. others.Select(o => o.Build())])),
                progress,
                ct ?? TestContext.Current.CancellationToken);
    }

    // The graphs add their requests after the rig is built, so the tree is indexed on first use.
    private sealed class LazyResolver(List<CollectionNode> requests) : IFlowRequestResolver
    {
        private TreeFlowRequestResolver? _tree;

        private TreeFlowRequestResolver Tree => _tree ??= new TreeFlowRequestResolver(requests);

        public RunItem? Find(Guid requestId) => Tree.Find(requestId);

        public IReadOnlyList<RunItem> All => Tree.All;
    }

    private static HttpResponseData Response(int status) =>
        new(status, "", [new("Content-Type", "application/json")], Encoding.UTF8.GetBytes(""), TimeSpan.FromMilliseconds(5), "http://a/");

    private static FlowAssignment Text(string variable, string value) => new(variable, FlowValueSources.Text, value);

    private static FlowNode Assign(FlowNode node, params FlowAssignment[] assignments) => node with { Assignments = assignments };

    [Fact]
    public async Task A_child_request_sees_a_mapped_input_and_the_default_of_an_unmapped_one()
    {
        var rig = new Rig();
        Graph child = rig.Graph("child");
        child.Inputs.AddRange([new FlowInput("user", null), new FlowInput("role", "guest")]);
        child.Link(child.Start, FlowPorts.Out, child.Request("get", "http://h/{{user}}/{{role}}"));
        Graph root = rig.Graph();
        root.Link(root.Start, FlowPorts.Out, root.Call(child, set: n => n with { Inputs = [Text("user", "bob")] }));

        var result = await rig.RunAsync(root, [child]);

        Assert.Equal(RunStatus.Completed, result.Status);
        Assert.Equal(["http://h/bob/guest"], rig.Sent);
    }

    [Fact]
    public async Task The_child_does_not_see_an_unmapped_caller_variable()
    {
        var rig = new Rig();
        Graph child = rig.Graph("child");
        child.Outputs.Add(new FlowOutput("copy"));
        FlowNode copy = child.Add(FlowNodeKind.SetVariable, "copy", n => Assign(n, new FlowAssignment("copy", FlowValueSources.Variable, "secret")));
        child.Link(child.Start, FlowPorts.Out, copy);
        Graph root = rig.Graph();
        root.Variables.Add(new KeyValueEntry("secret", "s"));
        root.Link(root.Start, FlowPorts.Out, root.Call(child));

        var result = await rig.RunAsync(root, [child]);

        Assert.Equal(Strings.FlowVariableCleared("copy"), Assert.Single(result.Steps.Single(s => s.NodeName == "copy").Console).Message);
        Assert.Equal(Strings.FlowOutputNotSet("copy", "child"), Assert.Single(result.Steps.Single(s => s.Kind == FlowNodeKind.Flow).Console).Message);
        Assert.Equal(["secret"], result.VariableNames);
    }

    [Fact]
    public async Task Declared_outputs_are_copied_under_their_name_or_the_mapped_one_and_an_unset_output_warns()
    {
        var rig = new Rig();
        Graph child = rig.Graph("child");
        child.Outputs.AddRange([new FlowOutput("token"), new FlowOutput("renamed"), new FlowOutput("skip"), new FlowOutput("missing")]);
        FlowNode set = child.Add(FlowNodeKind.SetVariable, "set", n => Assign(n, Text("token", "abc"), Text("renamed", "r"), Text("skip", "s"), Text("other", "o")));
        child.Link(child.Start, FlowPorts.Out, set);
        Graph root = rig.Graph();
        FlowNode call = root.Call(child, set: n => n with { Outputs = [new FlowOutputMapping("renamed", "alias"), new FlowOutputMapping("skip", "")] });
        root.Link(root.Start, FlowPorts.Out, call).Link(call, FlowPorts.Out, root.Request("after", "http://h/{{token}}/{{alias}}"));

        var result = await rig.RunAsync(root, [child]);

        Assert.Equal(["http://h/abc/r"], rig.Sent);
        Assert.Equal(["token", "alias"], result.VariableNames);
        FlowStepResult step = result.Steps.Single(s => s.Kind == FlowNodeKind.Flow);
        Assert.Equal(Strings.FlowOutputNotSet("missing", "child"), Assert.Single(step.Console).Message);
    }

    [Fact]
    public async Task The_child_end_ends_only_the_child_and_its_input_reaches_out()
    {
        var rig = new Rig((r, _) => Task.FromResult(SendResult.Success(Response(r.Url == "http://h/child" ? 201 : 200))));
        Graph child = rig.Graph("child");
        FlowNode get = child.Request("get", "http://h/child");
        FlowNode end = child.Add(FlowNodeKind.End, "end");
        child.Link(child.Start, FlowPorts.Out, get).Link(get, FlowPorts.Out, end);
        Graph root = rig.Graph();
        FlowNode call = root.Call(child);
        FlowNode check = root.Add(FlowNodeKind.Assert, "check", n => n with { Checks = [new FlowCheck(FlowValueSources.Status, "", FlowOperators.Equal, "201")] });
        root.Link(root.Start, FlowPorts.Out, call).Link(call, FlowPorts.Out, check).Link(check, FlowPorts.Pass, root.Request("after", "http://h/after"));

        var result = await rig.RunAsync(root, [child]);

        Assert.Equal(RunStatus.Completed, result.Status);
        Assert.Equal(["http://h/child", "http://h/after"], rig.Sent);
        FlowStepResult step = result.Steps.Single(s => s.Kind == FlowNodeKind.Flow);
        Assert.Equal((FlowStepOutcome.Passed, FlowPorts.Out), (step.Outcome, step.Port));
    }

    [Fact]
    public async Task A_nested_assert_failure_makes_the_flow_step_failed_on_out()
    {
        var rig = new Rig();
        Graph child = rig.Graph("child");
        child.Link(child.Start, FlowPorts.Out, child.Add(FlowNodeKind.Assert, "check", n => n with { Checks = [new FlowCheck(FlowValueSources.Status, "", FlowOperators.Equal, "200")] }));
        Graph root = rig.Graph();
        root.Link(root.Start, FlowPorts.Out, root.Call(child));

        var result = await rig.RunAsync(root, [child]);

        FlowStepResult step = result.Steps.Single(s => s.Kind == FlowNodeKind.Flow);
        Assert.Equal((FlowStepOutcome.Failed, FlowPorts.Out), (step.Outcome, step.Port));
        Assert.Equal(RunStatus.Completed, result.Status);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task An_unrouted_child_error_goes_to_the_error_port_or_fails_the_run(bool routed)
    {
        var rig = new Rig();
        Graph child = rig.Graph("child");
        child.Link(child.Start, FlowPorts.Out, child.Add(FlowNodeKind.Request, "gone", n => n with { RequestId = Guid.NewGuid() }));
        Graph root = rig.Graph();
        FlowNode call = root.Call(child);
        root.Link(root.Start, FlowPorts.Out, call);
        if (routed)
        {
            root.Link(call, FlowPorts.Error, root.Add(FlowNodeKind.Condition, "seen"));
        }

        var result = await rig.RunAsync(root, [child]);

        string nested = Strings.FlowNodeFailed("gone", Strings.FlowRequestMissing("gone"));
        FlowStepResult step = result.Steps.Single(s => s.Kind == FlowNodeKind.Flow);
        Assert.Equal(FlowStepOutcome.Error, step.Outcome);
        Assert.Equal(nested, step.Error);
        if (routed)
        {
            Assert.Equal(RunStatus.Completed, result.Status);
            Assert.Equal(FlowPorts.Error, step.Port);
            Assert.Equal("seen", result.Steps[^1].NodeName);
        }
        else
        {
            Assert.Equal(RunStatus.Failed, result.Status);
            Assert.Equal(Strings.FlowNodeFailed("sub", nested), result.Error);
        }
    }

    [Fact]
    public async Task A_missing_flow_and_an_invalid_child_are_node_errors()
    {
        var rig = new Rig();
        Graph invalid = rig.Graph("invalid");
        invalid.Add(FlowNodeKind.Start, "second start");
        Graph middle = rig.Graph("middle");
        FlowNode missing = middle.Add(FlowNodeKind.Flow, "missing", n => n with { FlowId = Guid.NewGuid() });
        FlowNode bad = middle.Call(invalid, "bad");
        FlowNode join = middle.Add(FlowNodeKind.Condition, "join");
        middle.Link(middle.Start, FlowPorts.Out, missing).Link(missing, FlowPorts.Error, bad).Link(bad, FlowPorts.Error, join);
        Graph root = rig.Graph();
        root.Link(root.Start, FlowPorts.Out, root.Call(middle));

        var result = await rig.RunAsync(root, [middle, invalid]);

        Assert.Equal(RunStatus.Completed, result.Status);
        FlowStepResult first = result.Steps.Single(s => s.NodeName == "missing");
        Assert.Equal((FlowStepOutcome.Error, Strings.FlowSubFlowMissing("missing")), (first.Outcome, first.Error));
        FlowStepResult second = result.Steps.Single(s => s.NodeName == "bad");
        Assert.Equal((FlowStepOutcome.Error, Strings.FlowSubFlowInvalid("invalid")), (second.Outcome, second.Error));
        Assert.Equal(invalid.Id, second.CalledFlowId);
    }

    [Fact]
    public async Task A_call_at_depth_nine_is_a_node_error()
    {
        var rig = new Rig();
        List<Graph> chain = [.. Enumerable.Range(0, 10).Select(i => rig.Graph("f" + i))];
        for (int i = 0; i < 9; i++)
        {
            chain[i].Link(chain[i].Start, FlowPorts.Out, chain[i].Call(chain[i + 1], "call" + i));
        }

        var result = await rig.RunAsync(chain[0], chain.Skip(1));

        Assert.Equal(RunStatus.Failed, result.Status);
        FlowStepResult deepest = result.Steps.Single(s => s.NodeName == "call8");
        Assert.Equal((8, Strings.FlowSubFlowDepth), (deepest.Depth, deepest.Error));
        Assert.Equal(8, result.Steps.Max(s => s.Depth));
    }

    [Fact]
    public async Task A_self_call_throws()
    {
        var rig = new Rig();
        Graph root = rig.Graph();
        root.Link(root.Start, FlowPorts.Out, root.Call(root));

        var ex = await Assert.ThrowsAsync<ArgumentException>(() => rig.RunAsync(root, []));

        Assert.StartsWith(FlowIssueCodes.SubFlowCycle, ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_step_guard_counts_nested_steps()
    {
        var rig = new Rig();
        Graph child = rig.Graph("child");
        FlowNode loop = child.Add(FlowNodeKind.SetVariable, "loop");
        child.Link(child.Start, FlowPorts.Out, loop).Link(loop, FlowPorts.Out, loop);
        Graph root = rig.Graph();
        FlowNode call = root.Call(child);
        root.Link(root.Start, FlowPorts.Out, call).Link(call, FlowPorts.Error, root.Add(FlowNodeKind.Condition, "never"));

        var result = await rig.RunAsync(root, [child]);

        Assert.Equal(RunStatus.Failed, result.Status);
        Assert.Equal(Strings.FlowStepGuard, result.Error);
        // The flow step that was running when the guard stopped the run is not recorded.
        Assert.Equal(FlowLimits.MaxSteps - 1, result.Steps.Count);
        Assert.Equal(FlowLimits.MaxSteps - 1, result.Steps[^1].Index);
        Assert.DoesNotContain(result.Steps, s => s.NodeName == "never");
    }

    [Fact]
    public async Task Cancelling_inside_the_child_keeps_the_earlier_steps()
    {
        using CancellationTokenSource cts = new();
        var rig = new Rig((r, _) =>
        {
            if (r.Url == "http://h/2")
            {
                cts.Cancel();
                return Task.FromResult(SendResult.Fail(SendFailureKind.Canceled, "canceled"));
            }

            return Task.FromResult(SendResult.Success(Response(200)));
        });
        Graph child = rig.Graph("child");
        FlowNode first = child.Request("first", "http://h/1");
        child.Link(child.Start, FlowPorts.Out, first).Link(first, FlowPorts.Out, child.Request("second", "http://h/2"));
        Graph root = rig.Graph();
        FlowNode call = root.Call(child);
        root.Link(root.Start, FlowPorts.Out, call).Link(call, FlowPorts.Out, root.Request("after", "http://h/after"));

        var result = await rig.RunAsync(root, [child], ct: cts.Token);

        Assert.Equal(RunStatus.Canceled, result.Status);
        Assert.Equal(["start", "start", "first"], result.Steps.Select(s => s.NodeName));
        Assert.Equal(["http://h/1", "http://h/2"], rig.Sent);
    }

    [Fact]
    public async Task Steps_are_in_start_order_with_parent_and_depth_and_progress_carries_the_depth()
    {
        var rig = new Rig();
        Graph child = rig.Graph("child");
        FlowNode get = child.Request("get", "http://h/child");
        child.Link(child.Start, FlowPorts.Out, get).Link(get, FlowPorts.Out, child.Add(FlowNodeKind.End, "end"));
        Graph root = rig.Graph();
        FlowNode call = root.Call(child);
        root.Link(root.Start, FlowPorts.Out, call).Link(call, FlowPorts.Out, root.Request("after", "http://h/after"));
        List<FlowRunProgress> seen = [];

        var result = await rig.RunAsync(root, [child], new SyncProgress(seen));

        Assert.Equal([0, 1, 2, 3, 4, 5], result.Steps.Select(s => s.Index));
        Assert.Equal(["start", "sub", "start", "get", "end", "after"], result.Steps.Select(s => s.NodeName));
        Assert.Equal([null, null, 1, 1, 1, null], result.Steps.Select(s => s.ParentIndex));
        Assert.Equal([0, 0, 1, 1, 1, 0], result.Steps.Select(s => s.Depth));
        FlowStepResult step = result.Steps[1];
        Assert.Equal((child.Id, "child"), (step.CalledFlowId, step.CalledFlowName));
        Assert.Null(result.Steps[3].CalledFlowId);
        Assert.Equal([0, 0, 1, 1, 1, 0], seen.Where(p => p.RunningNodeId is not null).Select(p => p.Depth));
        Assert.Equal(["start", "start", "get", "end", "sub", "after"], seen.Where(p => p.Step is not null).Select(p => p.Step!.NodeName));
    }
}
