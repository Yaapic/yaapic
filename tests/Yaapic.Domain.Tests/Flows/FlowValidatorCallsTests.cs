using Yaapic.Domain.Flows;

namespace Yaapic.Domain.Tests.Flows;

public class FlowValidatorCallsTests
{
    private static FlowNode Call(Guid? id) => FlowNode.Create(FlowNodeKind.Flow, "call", 0, 0) with { FlowId = id };

    /// <summary>A valid flow (start to end) holding the given extra nodes chained after start.</summary>
    private static FlowDefinition Make(params FlowNode[] calls)
    {
        var start = FlowNode.Create(FlowNodeKind.Start, "s", 0, 0);
        var end = FlowNode.Create(FlowNodeKind.End, "e", 0, 0);
        var nodes = new List<FlowNode> { start };
        nodes.AddRange(calls);
        nodes.Add(end);
        var edges = new List<FlowEdge>();
        for (var i = 0; i < nodes.Count - 1; i++)
        {
            edges.Add(new FlowEdge(Guid.NewGuid(), nodes[i].Id, FlowPorts.Out, nodes[i + 1].Id));
        }

        foreach (var c in calls)
        {
            edges.Add(new FlowEdge(Guid.NewGuid(), c.Id, FlowPorts.Error, end.Id));
        }

        return new FlowDefinition(Guid.NewGuid(), "f", [], nodes, edges);
    }

    private static IReadOnlyList<FlowIssue> Check(FlowDefinition flow, params FlowDefinition[] others) =>
        FlowValidator.ValidateCalls(flow, [flow, .. others]);

    [Fact]
    public void No_flow_node_or_valid_call_gives_no_issue()
    {
        Assert.Empty(Check(Make()));
        var b = Make() with { Inputs = [new FlowInput("a", null), new FlowInput("d", "x")] };
        var node = Call(b.Id) with { Inputs = [new FlowAssignment("a", FlowValueSources.Variable, "v")] };
        Assert.Empty(Check(Make(node), b));
    }

    [Fact]
    public void Missing_flow()
    {
        var node = Call(Guid.NewGuid());
        var issue = Assert.Single(Check(Make(node)));
        Assert.Equal((FlowIssueCodes.FlowNotFound, node.Id), (issue.Code, issue.NodeId!.Value));
    }

    [Fact]
    public void Self_call_and_two_flow_cycle()
    {
        var self = Call(Guid.Empty);
        var a = Make(self);
        var selfCall = self with { FlowId = a.Id };
        a = a with { Nodes = [.. a.Nodes.Select(n => n.Id == self.Id ? selfCall : n)] };
        Assert.Contains(Check(a), i => i.Code == FlowIssueCodes.SubFlowCycle && i.NodeId == self.Id);

        var b = Make();
        var toB = Call(b.Id);
        var a2 = Make(toB);
        var b2 = Make(Call(a2.Id)) with { Id = b.Id };
        Assert.Contains(Check(a2, b2), i => i.Code == FlowIssueCodes.SubFlowCycle && i.NodeId == toB.Id);
        // The unsaved edit of a2 drops the call: the saved copy in flows is ignored.
        var edited = a2 with { Nodes = [.. a2.Nodes.Where(n => n.Id != toB.Id)], Edges = [] };
        Assert.DoesNotContain(Check(edited, a2, b2), i => i.Code == FlowIssueCodes.SubFlowCycle);
    }

    [Fact]
    public void Cycle_between_other_flows_terminates_without_issue()
    {
        var b = Make();
        var c = Make(Call(b.Id));
        b = Make(Call(c.Id)) with { Id = b.Id };
        var a = Make(Call(b.Id));
        Assert.DoesNotContain(Check(a, b, c), i => i.Code == FlowIssueCodes.SubFlowCycle);
    }

    [Fact]
    public void Invalid_called_flow()
    {
        var b = new FlowDefinition(Guid.NewGuid(), "b", [], [], []);
        Assert.Contains(Check(Make(Call(b.Id)), b), i => i.Code == FlowIssueCodes.SubFlowInvalid);
    }

    [Fact]
    public void Missing_required_input_and_unknown_mappings()
    {
        var b = Make() with { Inputs = [new FlowInput("a", null)], Outputs = [new FlowOutput("o")] };
        var node = Call(b.Id) with
        {
            Inputs = [new FlowAssignment("zz", FlowValueSources.Variable, "v")],
            Outputs = [new FlowOutputMapping("nope", "v")],
        };
        var issues = Check(Make(node), b);
        Assert.Equal(
            [FlowIssueCodes.SubFlowInputMissing, FlowIssueCodes.SubFlowInputUnknown, FlowIssueCodes.SubFlowOutputUnknown],
            issues.Select(i => i.Code));
        Assert.Equal(FlowIssueSeverity.Error, issues[0].Severity);
        Assert.All(issues.Skip(1), i => Assert.Equal(FlowIssueSeverity.Warning, i.Severity));
    }
}
