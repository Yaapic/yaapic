using System.Security.Cryptography;
using System.Text.Json;
using System.Xml.Linq;
using Yaapic.Domain.Collections;
using Yaapic.Domain.Flows;
using Yaapic.Domain.Http;
using Yaapic.Infrastructure.Storage;
using Yaapic.Infrastructure.Tests;
using Yaapic.Infrastructure.Tests.EndToEnd;

namespace Yaapic.Cli.Tests;

public sealed class FlowCommandTests : IDisposable
{
    private const string Secret = "tok-Secret-4711";

    private readonly LoopbackServer _server = new();
    private readonly string _root = Path.Combine(Path.GetTempPath(), "yaapic-cli-flow-" + Guid.NewGuid().ToString("N"));
    private readonly string _out = Path.Combine(Path.GetTempPath(), "yaapic-cli-flow-out-" + Guid.NewGuid().ToString("N"));

    public FlowCommandTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        _server.Dispose();
        TempWorkspace.Delete(_root);
        TempWorkspace.Delete(_out);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<Guid> RequestAsync(string path, params KeyValueEntry[] headers)
    {
        var folder = FolderDefinition.Create("Col");
        await new FileCollectionStore(_root).SaveFolderAsync(folder, null, Ct);
        var request = HttpRequestDefinition.Create("R1") with { Url = _server.BaseUrl + path, Headers = headers };
        await new FileRequestStore(_root).SaveAsync(request, Ct);
        await new FileCollectionStore(_root).MoveAsync(request.Id, folder.Id, Ct);
        return request.Id;
    }

    private static FlowEdge Edge(FlowNode a, string port, FlowNode b) => new(Guid.NewGuid(), a.Id, port, b.Id);

    private static FlowNode AssertStatus(string status) =>
        FlowNode.Create(FlowNodeKind.Assert, "Check", 0, 0) with { Checks = [new FlowCheck(FlowValueSources.Status, "", FlowOperators.Equal, status)] };

    // Start -> R1 -> assert -> End.
    private async Task<Guid> SaveFlowAsync(string name, Guid requestId, string expectedStatus, bool withStart = true)
    {
        var start = FlowNode.Create(FlowNodeKind.Start, "Start", 0, 0);
        var request = FlowNode.Create(FlowNodeKind.Request, "R1", 0, 0) with { RequestId = requestId };
        var assert = AssertStatus(expectedStatus);
        var end = FlowNode.Create(FlowNodeKind.End, "End", 0, 0);
        var flow = FlowDefinition.Create(name) with
        {
            Nodes = [.. withStart ? [start] : Array.Empty<FlowNode>(), request, assert, end],
            Edges = [Edge(start, FlowPorts.Out, request), Edge(request, FlowPorts.Out, assert), Edge(assert, FlowPorts.Pass, end)],
        };
        await new FileFlowStore(_root).SaveAsync(flow, Ct);
        return flow.Id;
    }

    private string Snapshot() => string.Join(
        "\n",
        Directory.EnumerateFileSystemEntries(_root, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal).Select(p =>
            Path.GetRelativePath(_root, p) + (File.Exists(p) ? ":" + Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(p))) : "")));

    private async Task<(int Code, string Out, string Err)> Run(string[] extra, Dictionary<string, string?>? env = null)
    {
        var before = Snapshot();
        var o = new StringWriter();
        var e = new StringWriter();
        var code = await CliProgram.RunAsync(["flow", _root, .. extra], o, e, env ?? [], Ct, _out);
        Assert.Equal(before, Snapshot());
        return (code, o.ToString().ReplaceLineEndings("\n"), e.ToString().ReplaceLineEndings("\n"));
    }

    [Fact]
    public async Task A_passing_flow_exits_0_and_prints_its_steps()
    {
        await SaveFlowAsync("Smoke", await RequestAsync("/status/200"), "200");

        var (code, o, _) = await Run(["--flow", "Smoke"]);

        Assert.Equal(0, code);
        Assert.Matches(@"PASS +\d+\. R1 \(request\) 200 \d+ ms", o);
        Assert.Contains("(assert)", o, StringComparison.Ordinal);
        Assert.Matches(@"4 steps, 1 requests, 1 tests passed, 0 failed, 0 errors in \d+ ms", o);
        Assert.Contains("/status/200", _server.Hits);
    }

    [Fact]
    public async Task A_failing_assert_exits_1_and_a_flow_can_be_found_by_id()
    {
        var id = await SaveFlowAsync("Smoke", await RequestAsync("/status/200"), "201");

        var (code, o, _) = await Run(["--flow", id.ToString("D")]);

        Assert.Equal(1, code);
        Assert.Contains("FAIL", o, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Unknown_and_ambiguous_names_exit_3()
    {
        var request = await RequestAsync("/status/200");
        await SaveFlowAsync("Twin", request, "200");
        await SaveFlowAsync("Twin", request, "200");

        var (code, _, e) = await Run(["--flow", "Nope"]);
        Assert.Equal(3, code);
        Assert.Equal("error: No flow named 'Nope'.\n", e);

        (code, _, e) = await Run(["--flow", "Twin"]);
        Assert.Equal(3, code);
        Assert.Equal("error: Several flows are named 'Twin'; use the id.\n", e);
    }

    [Fact]
    public async Task An_invalid_flow_exits_3_without_sending()
    {
        await SaveFlowAsync("Broken", await RequestAsync("/status/200"), "200", withStart: false);

        var (code, o, e) = await Run(["--flow", "Broken"]);

        Assert.Equal(3, code);
        Assert.Equal("", o);
        Assert.Contains("error: Broken: the flow has no start node", e, StringComparison.Ordinal);
        Assert.Empty(_server.Hits);
    }

    [Fact]
    public async Task Json_and_junit_reports_are_written_and_parse()
    {
        await SaveFlowAsync("Smoke", await RequestAsync("/status/200"), "200");
        var json = Path.Combine(_out, "r.json");
        var xml = Path.Combine(_out, "r.xml");

        Assert.Equal(0, (await Run(["--flow", "Smoke", "--reporter", "json", "--output", json])).Code);
        Assert.Equal(0, (await Run(["--flow", "Smoke", "--reporter=junit", "--output", xml])).Code);

        using var doc = JsonDocument.Parse(await File.ReadAllBytesAsync(json, Ct));
        Assert.Equal(JsonValueKind.Object, doc.RootElement.ValueKind);
        Assert.NotNull(XDocument.Parse(await File.ReadAllTextAsync(xml, Ct)).Root);
    }

    [Fact]
    public async Task An_unwritable_report_path_exits_3()
    {
        await SaveFlowAsync("Smoke", await RequestAsync("/status/200"), "200");
        Directory.CreateDirectory(_out);

        var (code, _, e) = await Run(["--flow", "Smoke", "--reporter", "json", "--output", _out]);

        Assert.Equal(3, code);
        Assert.Contains("cannot write the report", e, StringComparison.Ordinal);
    }

    private async Task<(FlowDefinition Root, FlowDefinition Child)> SaveCallingFlowsAsync(string expected = "tok-1")
    {
        var folder = FolderDefinition.Create("Col");
        await new FileCollectionStore(_root).SaveFolderAsync(folder, null, Ct);
        var login = HttpRequestDefinition.Create("Login") with { Url = _server.BaseUrl + "/headers", Headers = [new KeyValueEntry("X-Token", "tok-1", true)] };
        var use = HttpRequestDefinition.Create("Use") with { Url = _server.BaseUrl + "/headers", Headers = [new KeyValueEntry("X-Token", "{{token}}", true)] };
        foreach (var r in new[] { login, use })
        {
            await new FileRequestStore(_root).SaveAsync(r, Ct);
            await new FileCollectionStore(_root).MoveAsync(r.Id, folder.Id, Ct);
        }

        var cs = FlowNode.Create(FlowNodeKind.Start, "Start", 0, 0);
        var send = FlowNode.Create(FlowNodeKind.Request, "Login", 0, 0) with { RequestId = login.Id };
        var set = FlowNode.Create(FlowNodeKind.SetVariable, "Keep", 0, 0) with { Assignments = [new FlowAssignment("token", FlowValueSources.Body, "X-Token")] };
        var child = FlowDefinition.Create("Child") with
        {
            Nodes = [cs, send, set],
            Edges = [Edge(cs, FlowPorts.Out, send), Edge(send, FlowPorts.Out, set)],
            Outputs = [new FlowOutput("token")],
        };
        var rs = FlowNode.Create(FlowNodeKind.Start, "Start", 0, 0);
        var call = FlowNode.Create(FlowNodeKind.Flow, "Sign in", 0, 0) with { FlowId = child.Id };
        var next = FlowNode.Create(FlowNodeKind.Request, "Use", 0, 0) with { RequestId = use.Id };
        var assert = FlowNode.Create(FlowNodeKind.Assert, "Echo", 0, 0) with
        {
            Checks = [new FlowCheck(FlowValueSources.Body, "X-Token", FlowOperators.Equal, expected)],
        };
        var root = FlowDefinition.Create("Root") with
        {
            Nodes = [rs, call, next, assert],
            Edges = [Edge(rs, FlowPorts.Out, call), Edge(call, FlowPorts.Out, next), Edge(next, FlowPorts.Out, assert)],
        };
        await new FileFlowStore(_root).SaveAsync(child, Ct);
        await new FileFlowStore(_root).SaveAsync(root, Ct);
        return (root, child);
    }

    [Fact]
    public async Task A_sub_flow_passes_its_output_on_and_prints_nested_lines_and_the_report_links_them()
    {
        await SaveCallingFlowsAsync();
        var json = Path.Combine(_out, "r.json");

        var (code, o, _) = await Run(["--flow", "Root", "--reporter", "json", "--output", json]);

        Assert.Equal(0, code);
        Assert.Matches(@"\n    PASS +\d+\. Login \(request\) 200 \d+ ms", o);
        Assert.Matches(@"\n  PASS +\d+\. Sign in \(flow: Child\)\n", o);
        var report = await File.ReadAllTextAsync(json, Ct);
        Assert.Contains("\"parent\"", report, StringComparison.Ordinal);
        Assert.Contains("\"subFlow\"", report, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_failing_nested_assert_exits_1()
    {
        await SaveCallingFlowsAsync("other");

        Assert.Equal(1, (await Run(["--flow", "Root"])).Code);
    }

    [Fact]
    public async Task A_missing_called_flow_and_a_cycle_exit_3()
    {
        var (root, _) = await SaveCallingFlowsAsync();
        var store = new FileFlowStore(_root);
        var missing = FlowNode.Create(FlowNodeKind.Flow, "Gone", 0, 0) with { FlowId = Guid.NewGuid() };
        await store.SaveAsync(root with { Nodes = [.. root.Nodes, missing] }, Ct);

        var (code, _, e) = await Run(["--flow", "Root"]);
        Assert.Equal(3, code);
        Assert.Contains("error: Gone: the called flow no longer exists", e, StringComparison.Ordinal);

        var self = FlowNode.Create(FlowNodeKind.Flow, "Again", 0, 0) with { FlowId = root.Id };
        await store.SaveAsync(root with { Nodes = [.. root.Nodes, self] }, Ct);
        (code, _, e) = await Run(["--flow", "Root"]);
        Assert.Equal(3, code);
        Assert.Contains("error: Again: the sub-flow calls this flow again (cycle)", e, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_missing_request_in_a_called_flow_prints_a_prefixed_warning()
    {
        var (_, child) = await SaveCallingFlowsAsync();
        var ghost = FlowNode.Create(FlowNodeKind.Request, "Ghost", 0, 0) with { RequestId = Guid.NewGuid() };
        await new FileFlowStore(_root).SaveAsync(child with { Nodes = [.. child.Nodes, ghost] }, Ct);

        var (_, _, e) = await Run(["--flow", "Root"]);

        Assert.Contains("warning: Child > Ghost: the request no longer exists", e, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_override_reaches_a_request_header_and_is_masked_in_the_output()
    {
        var request = await RequestAsync("/headers", new KeyValueEntry("X-Token", "{{token}}", true));
        var start = FlowNode.Create(FlowNodeKind.Start, "Start", 0, 0);
        var send = FlowNode.Create(FlowNodeKind.Request, "R1", 0, 0) with { RequestId = request };
        var assert = FlowNode.Create(FlowNodeKind.Assert, "Echo", 0, 0) with
        {
            Checks = [new FlowCheck(FlowValueSources.Body, "X-Token", FlowOperators.Equal, Secret)],
        };
        var flow = FlowDefinition.Create("Hdr") with
        {
            Nodes = [start, send, assert],
            Edges = [Edge(start, FlowPorts.Out, send), Edge(send, FlowPorts.Out, assert)],
        };
        await new FileFlowStore(_root).SaveAsync(flow, Ct);

        var (code, o, e) = await Run(["--flow", "Hdr"], new() { ["YAAPIC_VAR_token"] = Secret });

        Assert.Equal(0, code);
        Assert.DoesNotContain(Secret, o + e, StringComparison.Ordinal);
    }
}
