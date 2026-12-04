using Yaapic.Domain.Flows;
using Yaapic.Domain.Http;

namespace Yaapic.Domain.Tests.Flows;

public class FlowModelTests
{
    [Theory]
    [InlineData(FlowNodeKind.Start, "out")]
    [InlineData(FlowNodeKind.End, "")]
    [InlineData(FlowNodeKind.Request, "out,error")]
    [InlineData(FlowNodeKind.Script, "out,error")]
    [InlineData(FlowNodeKind.Condition, "true,false")]
    [InlineData(FlowNodeKind.ForEach, "item,done")]
    [InlineData(FlowNodeKind.Delay, "out")]
    [InlineData(FlowNodeKind.SetVariable, "out")]
    [InlineData(FlowNodeKind.Assert, "pass,fail")]
    [InlineData(FlowNodeKind.Flow, "out,error")]
    public void OutputsOf(FlowNodeKind kind, string expected) => Assert.Equal(expected, string.Join(",", FlowPorts.OutputsOf(kind)));

    [Fact]
    public void HasInput_all_but_start()
    {
        foreach (var k in Enum.GetValues<FlowNodeKind>())
        {
            Assert.Equal(k != FlowNodeKind.Start, FlowPorts.HasInput(k));
        }
    }

    [Fact]
    public void Kind_names_round_trip()
    {
        foreach (var k in Enum.GetValues<FlowNodeKind>())
        {
            Assert.True(FlowNodeKinds.TryParse(FlowNodeKinds.ToFileName(k), out var back));
            Assert.Equal(k, back);
        }

        Assert.Equal("setVariable", FlowNodeKinds.ToFileName(FlowNodeKind.SetVariable));
        Assert.False(FlowNodeKinds.TryParse("Start", out _));
        Assert.False(FlowNodeKinds.TryParse("nope", out _));
    }

    [Fact]
    public void Create_defaults_per_kind()
    {
        Assert.Equal(1000, FlowNode.Create(FlowNodeKind.Delay, "d", 0, 0).DelayMs);
        Assert.True(FlowNode.Create(FlowNodeKind.Script, "s", 0, 0).Script!.IsEmpty);
        var f = FlowNode.Create(FlowNodeKind.ForEach, "f", 0, 0).ForEach!;
        Assert.Equal((FlowValueSources.Body, "", "item", 1000), (f.Source, f.Name, f.ItemVariable, f.MaxItems));
        var r = FlowNode.Create(FlowNodeKind.Request, "r", 1, 2);
        Assert.Null(r.RequestId);
        Assert.Null(r.Script);
        Assert.Null(r.ForEach);
        Assert.Empty(r.Checks);
        Assert.Empty(r.Assignments);
        Assert.Equal(FlowMatch.All, r.Match);
        Assert.Equal((1d, 2d), (r.X, r.Y));
    }

    [Fact]
    public void Definition_create_has_one_start()
    {
        var d = FlowDefinition.Create("f");
        var n = Assert.Single(d.Nodes);
        Assert.Equal((FlowNodeKind.Start, "Start", 40d, 120d), (n.Kind, n.Name, n.X, n.Y));
        Assert.Empty(d.Edges);
        Assert.Empty(d.Variables);
        Assert.Same(n, d.FindNode(n.Id));
        Assert.Null(d.FindNode(Guid.NewGuid()));
    }

    private static FlowDefinition Sample()
    {
        var start = FlowNode.Create(FlowNodeKind.Start, "Start", 0, 0);
        var cond = FlowNode.Create(FlowNodeKind.Condition, "c", 100, 0) with { Checks = [new FlowCheck("status", "", "equals", "200")] };
        var set = FlowNode.Create(FlowNodeKind.SetVariable, "v", 200, 0) with { Assignments = [new FlowAssignment("a", "body", "x")] };
        return new FlowDefinition(Guid.NewGuid(), "f", [new KeyValueEntry("k", "v")], [start, cond, set], [new FlowEdge(Guid.NewGuid(), start.Id, "out", cond.Id)]);
    }

    [Fact]
    public void IsEquivalentTo_copy_true_and_differences_false()
    {
        var d = Sample();
        var copy = d with
        {
            Variables = [.. d.Variables],
            Edges = [.. d.Edges],
            Nodes = [.. d.Nodes.Select(n => n with { Checks = [.. n.Checks], Assignments = [.. n.Assignments] })],
        };
        Assert.True(d.IsEquivalentTo(copy));

        FlowDefinition Change(Func<FlowNode, FlowNode> f) => d with { Nodes = [.. d.Nodes.Select(f)] };
        Assert.False(d.IsEquivalentTo(Change(n => n.Kind == FlowNodeKind.Condition ? n with { Checks = [n.Checks[0] with { Value = "201" }] } : n)));
        Assert.False(d.IsEquivalentTo(Change(n => n.Kind == FlowNodeKind.SetVariable ? n with { Assignments = [n.Assignments[0] with { Name = "y" }] } : n)));
        Assert.False(d.IsEquivalentTo(Change(n => n.Kind == FlowNodeKind.Start ? n with { X = 20 } : n)));
        Assert.False(d.IsEquivalentTo(d with { Edges = [d.Edges[0] with { Port = "error" }] }));
        Assert.False(d.IsEquivalentTo(d with { Edges = [] }));
    }

    [Fact]
    public void NeedsValue_and_operators()
    {
        Assert.False(FlowOperators.NeedsValue("exists"));
        Assert.False(FlowOperators.NeedsValue("missing"));
        Assert.True(FlowOperators.NeedsValue("greaterThan"));
        Assert.Equal(9, FlowOperators.All.Count);
        Assert.Contains("lessThan", FlowOperators.All);
    }

    [Fact]
    public void Flow_kind_file_name_round_trips()
    {
        Assert.Equal("flow", FlowNodeKinds.ToFileName(FlowNodeKind.Flow));
        Assert.True(FlowNodeKinds.TryParse("flow", out var kind));
        Assert.Equal(FlowNodeKind.Flow, kind);
        Assert.True(FlowPorts.HasInput(FlowNodeKind.Flow));
    }

    [Fact]
    public void FlowInput_is_required_only_without_default()
    {
        Assert.True(new FlowInput("a", null).IsRequired);
        Assert.False(new FlowInput("a", "").IsRequired);
    }

    [Fact]
    public void IsEquivalentTo_sees_sub_flow_members()
    {
        var id = Guid.NewGuid();
        var node = FlowNode.Create(FlowNodeKind.Flow, "f", 0, 0) with
        {
            FlowId = id,
            Inputs = [new FlowAssignment("a", FlowValueSources.Variable, "x")],
            Outputs = [new FlowOutputMapping("o", "v")],
        };
        Assert.True(node.IsEquivalentTo(node with { }));
        Assert.False(node.IsEquivalentTo(node with { FlowId = Guid.NewGuid() }));
        Assert.False(node.IsEquivalentTo(node with { Inputs = [new FlowAssignment("b", FlowValueSources.Variable, "x")] }));
        Assert.False(node.IsEquivalentTo(node with { Outputs = [new FlowOutputMapping("o", "w")] }));

        var flow = FlowDefinition.Create("f") with { Inputs = [new FlowInput("a", null)], Outputs = [new FlowOutput("o")] };
        Assert.True(flow.IsEquivalentTo(flow with { }));
        Assert.False(flow.IsEquivalentTo(flow with { Inputs = [new FlowInput("a", "")] }));
        Assert.False(flow.IsEquivalentTo(flow with { Outputs = [new FlowOutput("p")] }));
    }
}
