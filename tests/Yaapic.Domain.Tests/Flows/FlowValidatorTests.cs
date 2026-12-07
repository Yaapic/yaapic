using Yaapic.Domain.Flows;
using Yaapic.Domain.Scripting;

namespace Yaapic.Domain.Tests.Flows;

public class FlowValidatorTests
{
    private static FlowNode N(FlowNodeKind kind) => FlowNode.Create(kind, kind.ToString(), 0, 0);

    private static FlowEdge E(FlowNode from, string port, FlowNode to) => new(Guid.NewGuid(), from.Id, port, to.Id);

    private static FlowDefinition Flow(FlowNode[] nodes, params FlowEdge[] edges) =>
        new(Guid.NewGuid(), "f", [], nodes, edges);

    /// <summary>Start to the node under test, to an end node: only the node itself can be at fault.</summary>
    private static FlowDefinition Around(FlowNode node)
    {
        var start = N(FlowNodeKind.Start);
        var end = N(FlowNodeKind.End);
        return Flow([start, node, end], E(start, FlowPorts.Out, node), E(node, FlowPorts.Out, end));
    }

    private static bool Has(FlowDefinition flow, string code) => FlowValidator.Validate(flow).Any(i => i.Code == code);

    private static FlowNode Req() => N(FlowNodeKind.Request) with { RequestId = Guid.NewGuid() };

    [Fact]
    public void Valid_three_node_flow_has_no_issue()
    {
        var start = N(FlowNodeKind.Start);
        var req = Req();
        var end = N(FlowNodeKind.End);
        var flow = Flow([start, req, end], E(start, FlowPorts.Out, req), E(req, FlowPorts.Out, end), E(req, FlowPorts.Error, end));

        var issues = FlowValidator.Validate(flow);

        Assert.Empty(issues);
        Assert.True(FlowValidator.CanRun(issues));
    }

    [Fact]
    public void NoStart_and_SeveralStarts()
    {
        Assert.True(Has(Flow([N(FlowNodeKind.End)]), FlowIssueCodes.NoStart));
        Assert.True(Has(Flow([N(FlowNodeKind.Start), N(FlowNodeKind.Start)]), FlowIssueCodes.SeveralStarts));
    }

    [Fact]
    public void TooManyNodes_501()
    {
        var nodes = Enumerable.Range(0, 501).Select(i => N(i == 0 ? FlowNodeKind.Start : FlowNodeKind.End)).ToArray();
        Assert.True(Has(Flow(nodes), FlowIssueCodes.TooManyNodes));
    }

    [Fact]
    public void TooManyEdges()
    {
        var start = N(FlowNodeKind.Start);
        var end = N(FlowNodeKind.End);
        var edges = Enumerable.Range(0, 1001).Select(_ => E(start, FlowPorts.Out, end)).ToArray();
        Assert.True(Has(Flow([start, end], edges), FlowIssueCodes.TooManyEdges));
    }

    [Fact]
    public void Edge_errors()
    {
        var start = N(FlowNodeKind.Start);
        var end = N(FlowNodeKind.End);
        var ghost = N(FlowNodeKind.End);
        Assert.True(Has(Flow([start, end], E(start, FlowPorts.Out, ghost)), FlowIssueCodes.EdgeUnknownNode));
        Assert.True(Has(Flow([start, end], E(start, "nope", end)), FlowIssueCodes.EdgeUnknownPort));
        Assert.True(Has(Flow([start, end], E(end, FlowPorts.Out, end)), FlowIssueCodes.EdgeUnknownPort));
        Assert.True(Has(Flow([start, end], E(start, FlowPorts.Out, start)), FlowIssueCodes.EdgeIntoStart));
        Assert.True(Has(Flow([start, end], E(start, FlowPorts.Out, end), E(start, FlowPorts.Out, end)), FlowIssueCodes.DuplicateEdge));
    }

    [Fact]
    public void Node_errors()
    {
        Assert.True(Has(Around(N(FlowNodeKind.Request)), FlowIssueCodes.RequestMissingId));
        Assert.True(Has(Around(N(FlowNodeKind.Script)), FlowIssueCodes.ScriptEmpty));
        Assert.False(Has(Around(N(FlowNodeKind.Script) with { Script = new ScriptBlock(ScriptLanguage.JavaScript, "x") }), FlowIssueCodes.ScriptEmpty));

        var each = N(FlowNodeKind.ForEach);
        Assert.True(Has(Around(each with { ForEach = each.ForEach! with { MaxItems = 0 } }), FlowIssueCodes.ForEachRange));
        Assert.True(Has(Around(each with { ForEach = each.ForEach! with { MaxItems = 10_001 } }), FlowIssueCodes.ForEachRange));
        Assert.True(Has(Around(each with { ForEach = each.ForEach! with { ItemVariable = " " } }), FlowIssueCodes.ForEachItemVariable));
        Assert.True(Has(Around(each with { ForEach = each.ForEach! with { Source = "x" } }), FlowIssueCodes.ForEachSource));
        Assert.False(Has(Around(each), FlowIssueCodes.ForEachRange));

        Assert.True(Has(Around(N(FlowNodeKind.Delay) with { DelayMs = -1 }), FlowIssueCodes.DelayRange));
        Assert.True(Has(Around(N(FlowNodeKind.Delay) with { DelayMs = 60_001 }), FlowIssueCodes.DelayRange));
        Assert.False(Has(Around(N(FlowNodeKind.Delay) with { DelayMs = 60_000 }), FlowIssueCodes.DelayRange));
    }

    [Fact]
    public void Check_and_assignment_errors()
    {
        var cond = N(FlowNodeKind.Condition);
        Assert.True(Has(Around(cond with { Checks = [new FlowCheck("x", "", FlowOperators.Equal, "")] }), FlowIssueCodes.CheckSource));
        Assert.True(Has(Around(cond with { Checks = [new FlowCheck(FlowValueSources.Status, "", "x", "")] }), FlowIssueCodes.CheckOperator));
        Assert.True(Has(Around(N(FlowNodeKind.Assert) with { Checks = [new FlowCheck(FlowValueSources.Status, "", "x", "")] }), FlowIssueCodes.CheckOperator));
        Assert.False(Has(Around(cond with { Checks = [new FlowCheck(FlowValueSources.Status, "", "x", "", Enabled: false)] }), FlowIssueCodes.CheckOperator));

        var set = N(FlowNodeKind.SetVariable);
        Assert.True(Has(Around(set with { Assignments = [new FlowAssignment("", FlowValueSources.Text, "")] }), FlowIssueCodes.AssignmentVariable));
        Assert.True(Has(Around(set with { Assignments = [new FlowAssignment("v", "x", "")] }), FlowIssueCodes.AssignmentSource));
    }

    [Fact]
    public void Warnings()
    {
        var start = N(FlowNodeKind.Start);
        var req = Req();
        var script = N(FlowNodeKind.Script) with { Script = new ScriptBlock(ScriptLanguage.JavaScript, "x") };
        var assert = N(FlowNodeKind.Assert);
        var orphan = N(FlowNodeKind.End);
        var flow = Flow([start, req, script, assert, orphan],
            E(start, FlowPorts.Out, req), E(req, FlowPorts.Out, script), E(script, FlowPorts.Out, assert));

        var issues = FlowValidator.Validate(flow);

        Assert.True(FlowValidator.CanRun(issues));
        Assert.Contains(issues, i => i.Code == FlowIssueCodes.Unreachable && i.NodeId == orphan.Id);
        Assert.Contains(issues, i => i.Code == FlowIssueCodes.ErrorPortOpen && i.NodeId == req.Id);
        Assert.Contains(issues, i => i.Code == FlowIssueCodes.ErrorPortOpen && i.NodeId == script.Id);
        Assert.Contains(issues, i => i.Code == FlowIssueCodes.FailPortOpen && i.NodeId == assert.Id);
        Assert.All(issues, i => Assert.Equal(FlowIssueSeverity.Warning, i.Severity));
    }

    [Fact]
    public void Errors_come_first()
    {
        var start = N(FlowNodeKind.Start);
        var bad = N(FlowNodeKind.Request);
        var issues = FlowValidator.Validate(Flow([start, bad], E(start, FlowPorts.Out, bad)));
        Assert.Equal(FlowIssueSeverity.Error, issues[0].Severity);
        Assert.Equal(FlowIssueSeverity.Warning, issues[^1].Severity);
        Assert.False(FlowValidator.CanRun(issues));
    }

    [Fact]
    public void Cycle_gives_no_issue()
    {
        var start = N(FlowNodeKind.Start);
        var req = Req();
        var cond = N(FlowNodeKind.Condition);
        var end = N(FlowNodeKind.End);
        var flow = Flow([start, req, cond, end],
            E(start, FlowPorts.Out, req), E(req, FlowPorts.Out, cond), E(req, FlowPorts.Error, end),
            E(cond, FlowPorts.True, end), E(cond, FlowPorts.False, req));

        Assert.Empty(FlowValidator.Validate(flow));
    }

    [Fact]
    public void CanConnect_rules()
    {
        var start = N(FlowNodeKind.Start);
        var cond = N(FlowNodeKind.Condition);
        var end = N(FlowNodeKind.End);
        var ghost = N(FlowNodeKind.End);
        var flow = Flow([start, cond, end], E(start, FlowPorts.Out, cond));

        Assert.True(FlowValidator.CanConnect(flow, cond.Id, FlowPorts.True, end.Id));
        Assert.True(FlowValidator.CanConnect(flow, cond.Id, FlowPorts.False, cond.Id));
        Assert.False(FlowValidator.CanConnect(flow, cond.Id, FlowPorts.True, ghost.Id));
        Assert.False(FlowValidator.CanConnect(flow, ghost.Id, FlowPorts.Out, end.Id));
        Assert.False(FlowValidator.CanConnect(flow, cond.Id, FlowPorts.Out, end.Id));
        Assert.False(FlowValidator.CanConnect(flow, end.Id, FlowPorts.Out, cond.Id));
        Assert.False(FlowValidator.CanConnect(flow, cond.Id, FlowPorts.True, start.Id));
        Assert.False(FlowValidator.CanConnect(flow, start.Id, FlowPorts.Out, cond.Id));
    }

    private static FlowNode Sub() => N(FlowNodeKind.Flow) with { FlowId = Guid.NewGuid() };

    [Fact]
    public void Flow_node_valid_has_no_issue()
    {
        var start = N(FlowNodeKind.Start);
        var sub = Sub() with { Inputs = [new FlowAssignment("a", FlowValueSources.Variable, "x")] };
        var end = N(FlowNodeKind.End);
        var flow = Flow([start, sub, end], E(start, FlowPorts.Out, sub), E(sub, FlowPorts.Out, end), E(sub, FlowPorts.Error, end));

        Assert.Empty(FlowValidator.Validate(flow));
    }

    [Fact]
    public void Flow_node_without_id_is_an_error() =>
        Assert.True(Has(Around(N(FlowNodeKind.Flow)), FlowIssueCodes.SubFlowMissingId));

    [Fact]
    public void Flow_node_input_rows_are_checked()
    {
        Assert.True(Has(Around(Sub() with { Inputs = [new FlowAssignment("", FlowValueSources.Variable, "x")] }), FlowIssueCodes.AssignmentVariable));
        Assert.True(Has(Around(Sub() with { Inputs = [new FlowAssignment("a", "nope", "x")] }), FlowIssueCodes.AssignmentSource));
    }

    [Fact]
    public void Flow_node_open_error_port_warns() =>
        Assert.Contains(FlowValidator.Validate(Around(Sub())), i => i.Code == FlowIssueCodes.ErrorPortOpen && i.Severity == FlowIssueSeverity.Warning);

    [Theory]
    [InlineData("")]
    [InlineData(" a")]
    [InlineData("a ")]
    public void Blank_or_padded_interface_names_are_errors(string name)
    {
        var flow = FlowDefinition.Create("f");
        Assert.True(Has(flow with { Inputs = [new FlowInput(name, null)] }, FlowIssueCodes.InterfaceName));
        Assert.True(Has(flow with { Outputs = [new FlowOutput(name)] }, FlowIssueCodes.InterfaceName));
    }

    [Fact]
    public void Duplicate_interface_names_are_errors()
    {
        var flow = FlowDefinition.Create("f");
        Assert.True(Has(flow with { Inputs = [new FlowInput("a", null), new FlowInput("a", "1")] }, FlowIssueCodes.InterfaceName));
        Assert.True(Has(flow with { Outputs = [new FlowOutput("a"), new FlowOutput("a")] }, FlowIssueCodes.InterfaceName));
        Assert.False(Has(flow with { Inputs = [new FlowInput("a", null)], Outputs = [new FlowOutput("a")] }, FlowIssueCodes.InterfaceName));
    }
}
