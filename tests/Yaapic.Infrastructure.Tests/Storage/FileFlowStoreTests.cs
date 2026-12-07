using Yaapic.Domain.Flows;
using Yaapic.Domain.Http;
using Yaapic.Domain.Scripting;
using Yaapic.Infrastructure.Storage;

namespace Yaapic.Infrastructure.Tests.Storage;

public sealed class FileFlowStoreTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "yaapic-" + Guid.NewGuid().ToString("N"));
    private string Flows => Path.Combine(_root, "flows");

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, true);
        }
    }

    private string[] FileNames() =>
        [.. Directory.GetFiles(Flows).Select(f => Path.GetFileName(f)).Order(StringComparer.Ordinal)];

    private static Guid G(char c) => Guid.Parse(new string(c, 8) + "-" + new string(c, 4) + "-" + new string(c, 4) + "-" + new string(c, 4) + "-" + new string(c, 12));

    private static FlowDefinition Full()
    {
        var check = new FlowCheck(FlowValueSources.Body, "$.items[0].sku", "contains", "a: b # c", true, "Has sku");
        return new FlowDefinition(
            G('1'), "Everything", [new("user", "alice"), new("off", "x", false)],
            [
                new(G('2'), FlowNodeKind.Start, "Start", 40, 120),
                new(G('3'), FlowNodeKind.End, "End", 20.5, 33.25),
                new(G('4'), FlowNodeKind.Request, "Login", 300, 120) { RequestId = G('9') },
                new(G('5'), FlowNodeKind.Script, "JS", 0, 0) { Script = new ScriptBlock(ScriptLanguage.JavaScript, "line1\n  indented\nline3\n") },
                new(G('6'), FlowNodeKind.Script, "Lua", 0, 0) { Script = new ScriptBlock(ScriptLanguage.Lua, " leading space\nprint('x')") },
                new(G('7'), FlowNodeKind.Condition, "If", 1, 2) { Match = FlowMatch.Any, Checks = [check, check with { Enabled = false, Label = "" }] },
                new(G('8'), FlowNodeKind.ForEach, "Each", 3, 4) { ForEach = new FlowForEach(FlowValueSources.Body, "$.items", "it", 25) },
                new(G('a'), FlowNodeKind.Delay, "Wait", 5, 6) { DelayMs = 500 },
                new(G('b'), FlowNodeKind.SetVariable, "Set", 7, 8) { Assignments = [new("token", FlowValueSources.Header, "X-Token")] },
                new(G('c'), FlowNodeKind.Assert, "Assert", 9, 10) { Checks = [check] },
            ],
            [new(G('d'), G('2'), FlowPorts.Out, G('4')), new(G('e'), G('4'), FlowPorts.Error, G('3'))]);
    }

    [Fact]
    public async Task RoundTripKeepsEveryNodeKindAndField()
    {
        var flow = Full();
        await new FileFlowStore(_root).SaveAsync(flow, CancellationToken.None);

        var list = await new FileFlowStore(_root).ListAsync(CancellationToken.None);

        Assert.Equal(["everything.flow.yaml"], FileNames());
        Assert.Empty(list.Warnings);
        Assert.True(flow.IsEquivalentTo(Assert.Single(list.Flows)));
    }

    [Fact]
    public void YamlMatchesExpectedLiteral()
    {
        var flow = new FlowDefinition(
            G('1'), "Checkout", [new("user", "alice")],
            [
                new(G('2'), FlowNodeKind.Start, "Start", 40, 120),
                new(G('3'), FlowNodeKind.Request, "Login", 300, 120) { RequestId = G('4') },
                new(G('5'), FlowNodeKind.Condition, "Logged in?", 560, 120)
                {
                    Checks = [new(FlowValueSources.Status, "", "lessThan", "400")],
                },
            ],
            [new(G('6'), G('2'), "out", G('3')), new(G('7'), G('3'), "out", G('5'))]);
        const string expected = """
            version: 1
            id: 11111111-1111-1111-1111-111111111111
            name: Checkout
            variables:
            - key: user
              value: alice
              enabled: true
            nodes:
            - id: 22222222-2222-2222-2222-222222222222
              kind: start
              name: Start
              x: 40
              y: 120
            - id: 33333333-3333-3333-3333-333333333333
              kind: request
              name: Login
              x: 300
              y: 120
              request: 44444444-4444-4444-4444-444444444444
            - id: 55555555-5555-5555-5555-555555555555
              kind: condition
              name: Logged in?
              x: 560
              y: 120
              match: all
              checks:
              - source: status
                name: ""
                operator: lessThan
                value: "400"
                enabled: true
                label: ""
            edges:
            - id: 66666666-6666-6666-6666-666666666666
              from: 22222222-2222-2222-2222-222222222222
              port: out
              to: 33333333-3333-3333-3333-333333333333
            - id: 77777777-7777-7777-7777-777777777777
              from: 33333333-3333-3333-3333-333333333333
              port: out
              to: 55555555-5555-5555-5555-555555555555

            """;
        Assert.Equal(expected.Replace("\r\n", "\n"), FlowYamlSerializer.Serialize(flow));
    }

    [Fact]
    public void ScriptIsWrittenAsLiteralBlockWithLanguage()
    {
        var node = new FlowNode(G('2'), FlowNodeKind.Script, "S", 0, 0) { Script = new ScriptBlock(ScriptLanguage.Lua, "a\nb\n") };
        var yaml = FlowYamlSerializer.Serialize(new FlowDefinition(G('1'), "F", [], [node], []));

        Assert.Contains("  script:\n    language: lua\n    source: |\n      a\n      b\n", yaml);
    }

    [Fact]
    public async Task RenameMovesFile()
    {
        var store = new FileFlowStore(_root);
        var flow = FlowDefinition.Create("Old");
        await store.SaveAsync(flow, CancellationToken.None);
        await store.SaveAsync(flow with { Name = "New" }, CancellationToken.None);

        Assert.Equal(["new.flow.yaml"], FileNames());
    }

    [Fact]
    public async Task SameNameGetsDistinctFiles()
    {
        var store = new FileFlowStore(_root);
        await store.SaveAsync(FlowDefinition.Create("Users"), CancellationToken.None);
        await store.SaveAsync(FlowDefinition.Create("users"), CancellationToken.None);

        Assert.Equal(["users-2.flow.yaml", "users.flow.yaml"], FileNames());
    }

    [Fact]
    public async Task DeleteRemovesFileAndUnknownIdIsNoOp()
    {
        var store = new FileFlowStore(_root);
        var flow = FlowDefinition.Create("A");
        await store.SaveAsync(flow, CancellationToken.None);
        await store.DeleteAsync(Guid.NewGuid(), CancellationToken.None);
        Assert.Single(FileNames());

        await store.DeleteAsync(flow.Id, CancellationToken.None);
        Assert.Empty(FileNames());
    }

    [Fact]
    public async Task ListIsSortedByName()
    {
        var store = new FileFlowStore(_root);
        await store.SaveAsync(FlowDefinition.Create("b"), CancellationToken.None);
        await store.SaveAsync(FlowDefinition.Create("A"), CancellationToken.None);

        var list = await store.ListAsync(CancellationToken.None);

        Assert.Equal(["A", "b"], list.Flows.Select(f => f.Name));
    }

    [Fact]
    public async Task CorruptFileAndWrongVersionAreSkippedWithWarnings()
    {
        var store = new FileFlowStore(_root);
        await store.SaveAsync(FlowDefinition.Create("Good"), CancellationToken.None);
        await File.WriteAllTextAsync(Path.Combine(Flows, "bad.flow.yaml"), "version: 1\nid: [unclosed", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(Path.Combine(Flows, "old.flow.yaml"), "version: 2\nid: 11111111-1111-1111-1111-111111111111\nname: X\n", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(Path.Combine(Flows, "none.flow.yaml"), "id: 11111111-1111-1111-1111-111111111111\nname: X\n", TestContext.Current.CancellationToken);

        var list = await new FileFlowStore(_root).ListAsync(CancellationToken.None);

        Assert.Equal(["Good"], list.Flows.Select(f => f.Name));
        Assert.Equal(3, list.Warnings.Count);
        Assert.StartsWith("bad.flow.yaml:", list.Warnings[0]);
        Assert.StartsWith("none.flow.yaml:", list.Warnings[1]);
        Assert.StartsWith("old.flow.yaml:", list.Warnings[2]);
    }

    [Fact]
    public async Task UnknownKindIsSkippedWithItsWarningAndItsEdgesAreDropped()
    {
        const string yaml = """
            version: 1
            id: 11111111-1111-1111-1111-111111111111
            name: F
            nodes:
            - id: 22222222-2222-2222-2222-222222222222
              kind: start
              name: Start
              x: 0
              y: 0
            - id: 33333333-3333-3333-3333-333333333333
              kind: teleport
              name: Warp
              x: 0
              y: 0
            - id: 44444444-4444-4444-4444-444444444444
              kind: end
              name: End
              x: 0
              y: 0
            edges:
            - id: 55555555-5555-5555-5555-555555555555
              from: 22222222-2222-2222-2222-222222222222
              port: out
              to: 33333333-3333-3333-3333-333333333333
            - id: 66666666-6666-6666-6666-666666666666
              from: 22222222-2222-2222-2222-222222222222
              port: out
              to: 44444444-4444-4444-4444-444444444444
            """;
        Directory.CreateDirectory(Flows);
        await File.WriteAllTextAsync(Path.Combine(Flows, "f.flow.yaml"), yaml, TestContext.Current.CancellationToken);

        var list = await new FileFlowStore(_root).ListAsync(CancellationToken.None);

        var flow = Assert.Single(list.Flows);
        Assert.Equal(2, flow.Nodes.Count);
        Assert.Equal(G('6'), Assert.Single(flow.Edges).Id);
        Assert.Equal(["f.flow.yaml: node 'Warp' has an unknown kind 'teleport' and was skipped."], list.Warnings);
    }

    private static FlowDefinition SubFlowSample() => new FlowDefinition(
        G('8'), "Login", [], [], [])
    {
        Inputs = [new("user", "alice"), new("password", null), new("empty", "")],
        Outputs = [new("token")],
    };

    [Fact]
    public void InterfaceAndFlowNodeRoundTrip()
    {
        var flow = SubFlowSample() with
        {
            Nodes =
            [
                new(G('9'), FlowNodeKind.Flow, "Log in", 300, 120)
                {
                    FlowId = G('8'),
                    Inputs = [new("password", FlowValueSources.Variable, "adminPassword")],
                    Outputs = [new("token", "authToken")],
                },
            ],
        };

        var (back, warnings) = FlowYamlSerializer.Deserialize(FlowYamlSerializer.Serialize(flow), "x.flow.yaml");

        Assert.Empty(warnings);
        Assert.True(flow.IsEquivalentTo(back));
        Assert.Null(back.Inputs[1].Default);
        Assert.Equal("", back.Inputs[2].Default);
    }

    [Fact]
    public void SubFlowYamlMatchesAdrSnippets()
    {
        var flow = SubFlowSample() with
        {
            Inputs = [new("user", "alice"), new("password", null)],
            Nodes =
            [
                new(G('9'), FlowNodeKind.Flow, "Log in", 300, 120)
                {
                    FlowId = G('8'),
                    Inputs = [new("password", FlowValueSources.Variable, "adminPassword")],
                    Outputs = [new("token", "authToken")],
                },
            ],
        };
        const string expected = """
            version: 1
            id: 88888888-8888-8888-8888-888888888888
            name: Login
            variables: []
            inputs:
            - name: user
              default: alice
            - name: password
            outputs:
            - name: token
            nodes:
            - id: 99999999-9999-9999-9999-999999999999
              kind: flow
              name: Log in
              x: 300
              y: 120
              flow: 88888888-8888-8888-8888-888888888888
              inputs:
              - variable: password
                source: variable
                name: adminPassword
              outputs:
              - output: token
                variable: authToken
            edges: []

            """;

        Assert.Equal(expected.Replace("\r\n", "\n"), FlowYamlSerializer.Serialize(flow));
    }

    [Fact]
    public void InvalidFlowGuidReadsAsNull()
    {
        var flow = SubFlowSample() with { Nodes = [new(G('9'), FlowNodeKind.Flow, "Log in", 0, 0) { FlowId = G('8') }] };
        var yaml = FlowYamlSerializer.Serialize(flow).Replace("flow: 88888888-8888-8888-8888-888888888888", "flow: nope");

        var (back, _) = FlowYamlSerializer.Deserialize(yaml, "x.flow.yaml");

        Assert.Null(back.Nodes[0].FlowId);
    }
}
