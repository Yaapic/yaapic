using Yaapic.Core.Flows;
using Yaapic.Domain.Collections;
using Yaapic.Domain.Flows;
using Yaapic.Domain.Http;

namespace Yaapic.Core.Tests.Flows;

public sealed class FlowTransferTests
{
    private static readonly HttpRequestDefinition Login = HttpRequestDefinition.Create("login");
    private static readonly TreeFlowRequestResolver Requests =
        new([CollectionNode.ForFolder(FolderDefinition.Create("api"), [CollectionNode.ForRequest(Login)])]);

    private static FlowDefinition Flow(string name, Guid? requestId = null, Guid? calls = null)
    {
        var flow = FlowDefinition.Create(name);
        var start = flow.Nodes[0];
        var nodes = new List<FlowNode> { start };
        if (requestId is { } r)
        {
            nodes.Add(FlowNode.Create(FlowNodeKind.Request, "req", 200, 0) with { RequestId = r });
        }

        if (calls is { } c)
        {
            nodes.Add(FlowNode.Create(FlowNodeKind.Flow, "sub", 400, 0) with { FlowId = c });
        }

        return flow with { Nodes = nodes };
    }

    [Fact]
    public void Export_includes_called_flows_transitively_once_and_the_request_paths()
    {
        var leaf = Flow("leaf", Login.Id);
        var middle = Flow("middle", calls: leaf.Id);
        var root = Flow("root", calls: middle.Id);
        var loop = root with { Nodes = [.. root.Nodes, FlowNode.Create(FlowNodeKind.Flow, "again", 0, 200) with { FlowId = root.Id }] };

        var bundle = FlowTransfer.Export([loop], [leaf, middle, root, Flow("other")], Requests);

        Assert.Equal(["root", "middle", "leaf"], bundle.Flows.Select(f => f.Name));
        Assert.Same(loop.Nodes, bundle.Flows[0].Nodes);
        Assert.Equal([new FlowRequestReference(Login.Id, "api/login")], bundle.Requests);
    }

    [Fact]
    public void Export_blanks_the_value_of_secret_variables()
    {
        var flow = Flow("f") with { Variables = [new("token", "s3cret", true, true), new("user", "alice")] };

        var exported = FlowTransfer.Export([flow], [], Requests).Flows.Single();

        Assert.Equal([new KeyValueEntry("token", "", true, true), new KeyValueEntry("user", "alice")], exported.Variables);
    }

    [Fact]
    public void Import_into_an_empty_workspace_keeps_flows_as_they_were()
    {
        var leaf = Flow("leaf", Login.Id);
        var root = Flow("root", calls: leaf.Id);
        var bundle = FlowTransfer.Export([root], [leaf], Requests);

        var plan = FlowTransfer.Plan(bundle, [], Requests, FlowCollision.Rename);

        Assert.Empty(plan.Notes);
        Assert.True(plan.Flows[0].IsEquivalentTo(root));
        Assert.True(plan.Flows[1].IsEquivalentTo(leaf));
    }

    [Fact]
    public void Rename_gives_a_new_id_and_name_and_remaps_the_callers()
    {
        var leaf = Flow("Leaf");
        var root = Flow("Root", calls: leaf.Id);
        var bundle = FlowTransfer.Export([root], [leaf], Requests);

        var plan = FlowTransfer.Plan(bundle, [root, leaf with { Name = "leaf" }], Requests, FlowCollision.Rename);

        Assert.Equal(["Root 2", "Leaf 2"], plan.Flows.Select(f => f.Name));
        Assert.DoesNotContain(plan.Flows, f => f.Id == root.Id || f.Id == leaf.Id);
        Assert.Equal(plan.Flows[1].Id, plan.Flows[0].Nodes.Single(n => n.Kind == FlowNodeKind.Flow).FlowId);
        Assert.Equal(
            [new FlowImportNote(FlowImportNoteKind.Renamed, "Root", "Root 2"), new FlowImportNote(FlowImportNoteKind.Renamed, "Leaf", "Leaf 2")],
            plan.Notes);
    }

    [Fact]
    public void Replace_keeps_the_existing_id_so_its_callers_still_call_it()
    {
        var existing = Flow("Shared");
        var imported = Flow("shared");
        var caller = Flow("Caller", calls: imported.Id);

        var plan = FlowTransfer.Plan(new FlowBundle([caller, imported], []), [existing], Requests, FlowCollision.Replace);

        Assert.Equal(existing.Id, plan.Flows[1].Id);
        Assert.Equal("shared", plan.Flows[1].Name);
        Assert.Equal(existing.Id, plan.Flows[0].Nodes.Single(n => n.Kind == FlowNodeKind.Flow).FlowId);
        Assert.Contains(new FlowImportNote(FlowImportNoteKind.Replaced, "shared", "Shared"), plan.Notes);
    }

    [Fact]
    public void Skip_leaves_the_existing_flow_and_points_callers_to_it()
    {
        var existing = Flow("Shared");
        var imported = Flow("Shared");
        var caller = Flow("Caller", calls: imported.Id);

        var plan = FlowTransfer.Plan(new FlowBundle([caller, imported], []), [existing], Requests, FlowCollision.Skip);

        Assert.Equal(["Caller"], plan.Flows.Select(f => f.Name));
        Assert.Equal(existing.Id, plan.Flows[0].Nodes.Single(n => n.Kind == FlowNodeKind.Flow).FlowId);
        Assert.Equal(["Shared"], FlowTransfer.Collisions(new FlowBundle([caller, imported], []), [existing]));
    }

    [Fact]
    public void Missing_references_are_reported_and_a_request_is_found_again_by_its_path()
    {
        var oldLogin = Guid.NewGuid();
        var gone = Guid.NewGuid();
        var lostFlow = Guid.NewGuid();
        var flow = Flow("f", oldLogin, lostFlow);
        flow = flow with { Nodes = [.. flow.Nodes, FlowNode.Create(FlowNodeKind.Request, "gone", 0, 300) with { RequestId = gone }] };
        var bundle = new FlowBundle([flow], [new(oldLogin, "api/login"), new(gone, "api/gone")]);

        var plan = FlowTransfer.Plan(bundle, [], Requests, FlowCollision.Rename);

        Assert.Equal(Login.Id, plan.Flows[0].Nodes[1].RequestId);
        Assert.Equal(gone, plan.Flows[0].Nodes[3].RequestId);
        Assert.Equal(
            [
                new FlowImportNote(FlowImportNoteKind.RequestRemapped, "f", "api/login"),
                new FlowImportNote(FlowImportNoteKind.FlowMissing, "f", lostFlow.ToString("D")),
                new FlowImportNote(FlowImportNoteKind.RequestMissing, "f", "api/gone"),
            ],
            plan.Notes);
    }

    [Fact]
    public void Duplicate_ids_oversized_and_invalid_flows_are_reported()
    {
        var flow = Flow("a");
        var huge = Flow("huge") with { Nodes = [.. Enumerable.Range(0, FlowLimits.MaxNodes + 1).Select(i => FlowNode.Create(FlowNodeKind.End, "e", i, 0))] };
        var invalid = Flow("bad") with { Nodes = [FlowNode.Create(FlowNodeKind.End, "e", 0, 0)] };

        var plan = FlowTransfer.Plan(new FlowBundle([flow, flow with { Name = "a again" }, huge, invalid], []), [], Requests, FlowCollision.Rename);

        Assert.Equal(["a", "bad"], plan.Flows.Select(f => f.Name));
        Assert.Equal(FlowImportNoteKind.Duplicate, plan.Notes[0].Kind);
        Assert.Equal(FlowImportNoteKind.Rejected, plan.Notes[1].Kind);
        Assert.Equal(new FlowImportNote(FlowImportNoteKind.Invalid, "bad", "1"), plan.Notes[2]);
    }
}
