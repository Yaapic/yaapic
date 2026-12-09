using Yaapic.Core.Flows;
using Yaapic.Core.Import;
using Yaapic.Domain.Flows;
using Yaapic.Domain.Scripting;
using Yaapic.Infrastructure.Storage;

namespace Yaapic.Infrastructure.Tests.Storage;

public sealed class FlowBundleSerializerTests
{
    private readonly FlowBundleSerializer _format = new();

    private static FlowDefinition Scripted(string name)
    {
        var flow = FlowDefinition.Create(name);
        // A script with a "---" line and a header-like line must stay inside its flow document.
        var script = FlowNode.Create(FlowNodeKind.Script, "s", 200, 0) with
        {
            Script = new ScriptBlock(ScriptLanguage.JavaScript, "const a = 1;\n---\nformat: yaapic-flows\n"),
        };
        return flow with
        {
            Variables = [new("user", "alice")],
            Nodes = [.. flow.Nodes, script],
            Edges = [new FlowEdge(Guid.NewGuid(), flow.Nodes[0].Id, FlowPorts.Out, script.Id)],
        };
    }

    [Fact]
    public void A_bundle_round_trips()
    {
        var bundle = new FlowBundle([Scripted("One"), Scripted("Two")], [new(Guid.NewGuid(), "api/login")]);

        var text = _format.Write(bundle);
        var read = _format.Read(text);

        Assert.StartsWith("format: yaapic-flows\nversion: 1\n", text, StringComparison.Ordinal);
        Assert.Equal(bundle.Requests, read.Requests);
        Assert.Equal(2, read.Flows.Count);
        Assert.All(bundle.Flows.Zip(read.Flows), p => Assert.True(p.First.IsEquivalentTo(p.Second)));
        Assert.Empty(read.Warnings);
    }

    [Fact]
    public void A_workspace_flow_file_imports_as_one_flow()
    {
        var flow = Scripted("Alone");

        var read = _format.Read(FlowYamlSerializer.Serialize(flow).Replace("\n", "\r\n"));

        Assert.True(Assert.Single(read.Flows).IsEquivalentTo(flow));
    }

    [Fact]
    public void A_newer_version_asks_to_update()
    {
        var ex = Assert.Throws<ImportException>(() => _format.Read("format: yaapic-flows\nversion: 2\n---\nversion: 2\n"));

        Assert.Contains("newer Yaapic", ex.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("")]
    [InlineData("openapi: 3.0.0\ninfo: {}\n")]
    [InlineData("format: yaapic-flows\nversion: 0\n")]
    [InlineData("format: yaapic-flows\nversion: [\n")]
    [InlineData("format: yaapic-flows\nversion: 1\n---\nversion: 1\nid: not-a-guid\nnodes: []\n")]
    [InlineData("format: yaapic-flows\nversion: 1\n---\nversion: 3\nid: 11111111-1111-1111-1111-111111111111\n")]
    public void Hostile_or_foreign_input_is_a_clear_import_error(string text) =>
        Assert.Throws<ImportException>(() => _format.Read(text));

    [Fact]
    public void Too_many_flows_are_refused()
    {
        var text = "format: yaapic-flows\nversion: 1\n" + string.Concat(Enumerable.Repeat("---\nversion: 1\n", FlowTransfer.MaxFlows + 1));

        Assert.Throws<ImportException>(() => _format.Read(text));
    }

    [Fact]
    public void An_unknown_node_kind_is_skipped_with_a_warning()
    {
        var flow = FlowDefinition.Create("f");
        var text = _format.Write(new FlowBundle([flow], [])).Replace("kind: start", "kind: teleport");

        var read = _format.Read(text);

        Assert.Empty(read.Flows[0].Nodes);
        Assert.Single(read.Warnings);
    }
}
