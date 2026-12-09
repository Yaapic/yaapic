using Yaapic.Core.Flows;
using Yaapic.Core.Variables;
using Yaapic.Domain.Environments;
using Yaapic.Domain.Flows;
using Yaapic.Domain.Http;
using Yaapic.Domain.Scripting;
using Yaapic.Localization;
using Yaapic.TestDoubles;
using Yaapic.ViewModels.Flows;
using Yaapic.ViewModels.Requests;

namespace Yaapic.ViewModels.Tests.Flows;

public sealed class FlowVariableScopeTests
{
    private static readonly Guid RequestId = Guid.NewGuid();
    private static readonly FlowNode Start = new(Guid.NewGuid(), FlowNodeKind.Start, "Start", 0, 0);
    private static readonly FlowNode Login = new(Guid.NewGuid(), FlowNodeKind.Request, "Login", 0, 0) { RequestId = RequestId };
    private static readonly FlowNode SetToken = new(Guid.NewGuid(), FlowNodeKind.SetVariable, "Keep token", 0, 0)
    {
        Assignments = [new FlowAssignment("token", FlowValueSources.Body, "$.token")],
    };

    private static readonly FlowNode Loop = new(Guid.NewGuid(), FlowNodeKind.ForEach, "People", 0, 0)
    {
        ForEach = new FlowForEach(FlowValueSources.Body, "$.results", "person"),
    };

    private static readonly FlowNode InLoop = new(Guid.NewGuid(), FlowNodeKind.Assert, "Has name", 0, 0);
    private static readonly FlowNode AfterLoop = new(Guid.NewGuid(), FlowNodeKind.Condition, "Done?", 0, 0);
    private static readonly FlowNode Late = new(Guid.NewGuid(), FlowNodeKind.SetVariable, "Late", 0, 0)
    {
        Assignments = [new FlowAssignment("late", FlowValueSources.Status, "")],
    };

    private static readonly FlowDefinition Flow = new(
        Guid.NewGuid(),
        "Main",
        [new KeyValueEntry("baseUrl", "https://swapi.dev"), new KeyValueEntry("off", "x") { Enabled = false }],
        [Start, Login, SetToken, Loop, InLoop, AfterLoop, Late],
        [
            Edge(Start, FlowPorts.Out, Login),
            Edge(Login, FlowPorts.Out, SetToken),
            Edge(SetToken, FlowPorts.Out, Loop),
            Edge(Loop, FlowPorts.Item, InLoop),
            Edge(Loop, FlowPorts.Done, AfterLoop),
            Edge(AfterLoop, FlowPorts.True, Late),
        ])
    {
        Inputs = [new FlowInput("user", "luke"), new FlowInput("password", null)],
    };

    private static FlowEdge Edge(FlowNode from, string port, FlowNode to) => new(Guid.NewGuid(), from.Id, port, to.Id);

    private static List<string> Names(FlowNode node, FlowDefinition? flow = null, IReadOnlyList<FlowDefinition>? flows = null) =>
        [.. FlowVariableScope.For(flow ?? Flow, node.Id, flows ?? []).Select(s => s.Name)];

    [Fact]
    public void Only_upstream_nodes_contribute()
    {
        Assert.DoesNotContain("token", Names(Login));
        Assert.Contains("token", Names(Loop));
        Assert.DoesNotContain("late", Names(AfterLoop));
        Assert.Contains("late", Names(Late, Flow with { Edges = [.. Flow.Edges, Edge(Late, FlowPorts.Out, Late)] }));
    }

    [Fact]
    public void Loop_variables_are_offered_inside_the_loop_only()
    {
        Assert.Equal(["person", "personIndex"], Names(InLoop).Take(2));
        Assert.DoesNotContain("person", Names(AfterLoop));
        Assert.DoesNotContain("person", Names(Loop));
    }

    [Fact]
    public void Order_is_loop_inputs_variables_then_upstream_nearest_first()
    {
        var scope = FlowVariableScope.For(Flow, InLoop.Id, []);
        Assert.Equal(["person", "personIndex", "user", "password", "baseUrl", "token"], scope.Select(s => s.Name));
        Assert.Equal(Strings.FlowsScopeLoop("People"), scope[0].ScopeLabel);
        Assert.Equal(Strings.FlowsInspectorRequired, scope[3].Preview);
        Assert.Equal("https://swapi.dev", scope[4].Preview);
        Assert.Equal(Strings.FlowsScopeSetBy("Keep token"), scope[5].ScopeLabel);
        Assert.All(scope, s => Assert.Equal(VariableScopeKind.Data, s.Scope));
    }

    [Fact]
    public void Sub_flow_outputs_use_the_mapped_variable_and_skip_unmapped_ones()
    {
        var child = new FlowDefinition(Guid.NewGuid(), "Auth", [], [], []) { Outputs = [new FlowOutput("token"), new FlowOutput("expires"), new FlowOutput("skip")] };
        var call = new FlowNode(Guid.NewGuid(), FlowNodeKind.Flow, "Auth call", 0, 0)
        {
            FlowId = child.Id,
            Outputs = [new FlowOutputMapping("token", "authToken"), new FlowOutputMapping("skip", "")],
        };
        var flow = new FlowDefinition(Guid.NewGuid(), "F", [], [Start, call, AfterLoop], [Edge(Start, FlowPorts.Out, call), Edge(call, FlowPorts.Out, AfterLoop)]);
        Assert.Equal(["authToken", "expires"], Names(AfterLoop, flow, [child]));
    }

    [Fact]
    public void Payload_request_is_the_nearest_upstream_request()
    {
        Assert.Equal(RequestId, FlowVariableScope.PayloadRequestId(Flow, InLoop.Id));
        Assert.Equal(Guid.Empty, FlowVariableScope.PayloadRequestId(Flow, Login.Id));
    }

    [Fact]
    public void Context_resolves_flow_variables_flags_unknown_ones_and_lists_them_first()
    {
        var scopes = new FakeVariableScopeProvider
        {
            Scopes = new VariableScopes(new EnvironmentDefinition(Guid.NewGuid(), "Dev", [new KeyValueEntry("host", "h")]), [], []),
        };
        var context = new VariableContext(RequestId, scopes, FlowVariableScope.For(Flow, InLoop.Id, []));

        var tokens = context.Tokenize("{{person}} {{host}} {{late}} {{$guid}}");
        Assert.Equal(
            [VariableTokenState.Resolved, VariableTokenState.Resolved, VariableTokenState.Unresolved, VariableTokenState.Dynamic],
            tokens.Select(t => t.State));
        Assert.Equal(Strings.FlowsScopeLoop("People"), context.CreatePopup("person").ScopeLabel);
        Assert.False(context.CreatePopup("person").CanEdit);

        var suggestions = context.Suggest("");
        Assert.Equal("person", suggestions[0].Name);
        Assert.True(suggestions.ToList().FindIndex(s => s.Name == "token") < suggestions.ToList().FindIndex(s => s.Name == "host"));
        Assert.Equal("token", context.Suggest("tok")[0].Name);
    }

    [Fact]
    public void Inspector_gives_template_fields_a_context_and_literal_fields_none()
    {
        var checks = InLoop with { Checks = [new FlowCheck(FlowValueSources.Header, "Content-Type", FlowOperators.Equal, "{{person}}")] };
        var canvas = new FlowCanvasViewModel(new TreeFlowRequestResolver([]));
        canvas.Load(Flow with { Nodes = [.. Flow.Nodes.Select(n => n.Id == InLoop.Id ? checks : n)] });
        var vm = new FlowInspectorViewModel(canvas, new FakeVariableScopeProvider());
        canvas.Select(InLoop.Id);

        var row = vm.Checks.Single();
        Assert.NotNull(row.ValueContext);
        Assert.Null(row.NameContext);
        Assert.Equal(Strings.FlowsHintHeader, row.NameHint);
        row.Source = FlowValueSources.Text;
        Assert.Same(row.ValueContext, row.NameContext);
        row.Source = FlowValueSources.Variable;
        Assert.Same(row.ValueContext, row.NameContext);
        Assert.Equal(VariableTokenState.Resolved, row.ValueContext!.Tokenize(row.Value).Single().State);

        canvas.Select(Loop.Id);
        Assert.Null(vm.ForEachNameContext);
        Assert.Equal(Strings.FlowsHintBody, vm.ForEachNameHint);
    }

    [Fact]
    public void Variables_a_script_sets_with_a_literal_name_are_offered_downstream()
    {
        var script = new FlowNode(Guid.NewGuid(), FlowNodeKind.Script, "Parse", 0, 0)
        {
            Script = new ScriptBlock(ScriptLanguage.JavaScript, "yaapic.variables.set(\"sessionId\", yaapic.response.json().id);"),
        };
        var flow = new FlowDefinition(Guid.NewGuid(), "F", [], [Start, script, AfterLoop], [Edge(Start, FlowPorts.Out, script), Edge(script, FlowPorts.Out, AfterLoop)]);

        var offered = Assert.Single(FlowVariableScope.For(flow, AfterLoop.Id, []));
        Assert.Equal("sessionId", offered.Name);
        Assert.Equal(Strings.FlowsScopeScriptOf("Parse"), offered.ScopeLabel);
        Assert.Empty(FlowVariableScope.For(flow, script.Id, []));
    }

    [Fact]
    public void Names_set_later_or_on_another_branch_get_a_reason()
    {
        var reasons = FlowVariableScope.NotBefore(Flow, Login.Id, []);
        Assert.Equal(Strings.FlowsScopeNotBefore("Keep token"), reasons["token"]);
        Assert.Equal(Strings.FlowsScopeNotBefore("People"), reasons["person"]);
        Assert.False(FlowVariableScope.NotBefore(Flow, InLoop.Id, []).ContainsKey("token"));
        Assert.Equal(Strings.FlowsScopeNotBefore("Late"), FlowVariableScope.NotBefore(Flow, AfterLoop.Id, [])["late"]);

        var context = new VariableContext(Guid.Empty, new FakeVariableScopeProvider(), FlowVariableScope.For(Flow, Login.Id, []), FlowVariableScope.NotBefore(Flow, Login.Id, []));
        Assert.Equal(Strings.FlowsScopeNotBefore("Keep token"), context.CreatePopup("token").Message);
        Assert.Equal(Strings.FlowsScopeNeverSet, context.CreatePopup("nope").Message);
        Assert.Equal(VariablePopupViewModel.UnresolvedMessage, new VariableContext(Guid.Empty, new FakeVariableScopeProvider()).CreatePopup("nope").Message);
    }

    [Fact]
    public void Last_run_variables_are_offered_unless_set_after_the_node()
    {
        FlowVariableValue[] lastRun = [new("late", "1", false, "Late"), new("dynamic", "abc", false, "Parse"), new("hidden", "s3cret", true, null)];

        var scope = FlowVariableScope.For(Flow, AfterLoop.Id, [], lastRun: lastRun);

        Assert.DoesNotContain("late", scope.Select(s => s.Name));
        var dynamic = scope.Single(s => s.Name == "dynamic");
        Assert.Equal(Strings.FlowsScopeLastRunBy("Parse"), dynamic.ScopeLabel);
        Assert.Equal("abc", dynamic.Preview);
        var hidden = scope.Single(s => s.Name == "hidden");
        Assert.Equal(Strings.FlowsScopeLastRun, hidden.ScopeLabel);
        Assert.Equal("", hidden.Preview);
    }

    [Fact]
    public async Task Assignment_rows_copy_their_reference()
    {
        string? copied = null;
        var row = new FlowAssignmentViewModel(new FlowAssignment(" {{token}} ", FlowValueSources.Body, "$.token"), _ => { }, _ => { }, copy: text =>
        {
            copied = text;
            return Task.CompletedTask;
        });

        Assert.Equal("{{token}}", row.Reference);
        await row.CopyReferenceCommand.ExecuteAsync(null);
        Assert.Equal("{{token}}", copied);
        row.Variable = " ";
        Assert.Equal("", row.Reference);
        Assert.False(row.CopyReferenceCommand.CanExecute(null));
    }

    [Fact]
    public void A_request_context_takes_a_flow_layer_later()
    {
        var context = new VariableContext(RequestId, new FakeVariableScopeProvider());
        var changed = 0;
        context.Changed += (_, _) => changed++;
        Assert.Equal(VariableTokenState.Unresolved, context.Tokenize("{{token}}").Single().State);

        context.SetFlowVariables(FlowVariableScope.For(Flow, Loop.Id, []));

        Assert.Equal(1, changed);
        Assert.Equal(VariableTokenState.Resolved, context.Tokenize("{{token}}").Single().State);
        Assert.Equal(Strings.FlowsScopeNeverSet, context.CreatePopup("nope").Message);
    }
}
