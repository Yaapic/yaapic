using Yaapic.Domain.Collections;
using Yaapic.Domain.Flows;
using Yaapic.Domain.Http;
using Yaapic.Infrastructure.Storage;

namespace Yaapic.Infrastructure.Tests.EndToEnd;

/// <summary>Flows and requests shared by the flow end-to-end tests of the shell and of <c>yaapic-cli</c>.</summary>
internal static class FlowSamples
{
    /// <summary>Builds an edge.</summary>
    public static FlowEdge Edge(FlowNode from, string port, FlowNode to) => new(Guid.NewGuid(), from.Id, port, to.Id);

    /// <summary>Builds a node, with its kind-specific settings applied by <paramref name="with"/>.</summary>
    public static FlowNode Node(FlowNodeKind kind, string name, Func<FlowNode, FlowNode>? with = null)
    {
        var node = FlowNode.Create(kind, name, 0, 0);
        return with is null ? node : with(node);
    }

    /// <summary>Builds a request node.</summary>
    public static FlowNode Call(string name, Guid requestId) => Node(FlowNodeKind.Request, name, n => n with { RequestId = requestId });

    /// <summary>Builds an assert node with one check.</summary>
    public static FlowNode Check(string name, string source, string path, string op, string value) =>
        Node(FlowNodeKind.Assert, name, n => n with { Checks = [new FlowCheck(source, path, op, value)] });

    /// <summary>Builds a set-variable node reading one value.</summary>
    public static FlowNode Set(string name, string variable, string source, string path) =>
        Node(FlowNodeKind.SetVariable, name, n => n with { Assignments = [new FlowAssignment(variable, source, path)] });

    /// <summary>Wires the nodes one after the other, each through the first port of the previous one.</summary>
    public static FlowDefinition Chain(string name, params FlowNode[] nodes) => FlowDefinition.Create(name) with
    {
        Nodes = nodes,
        Edges = [.. nodes.Zip(nodes.Skip(1), (a, b) => Edge(a, FlowPorts.OutputsOf(a.Kind)[0], b))],
    };

    /// <summary>A POST whose JSON body (echoed by <c>/graphql</c>) holds a token.</summary>
    public static HttpRequestDefinition LoginRequest(string baseUrl, string token = "abc") =>
        HttpRequestDefinition.Create("Login") with
        {
            Method = HttpMethodKind.Post,
            Url = baseUrl + "/graphql",
            Body = RequestBody.Raw(RawContentType.Json, "{\"query\":\"login\",\"token\":\"" + token + "\"}"),
        };

    /// <summary>A GET to the echo route sending <c>Authorization: Bearer {{variable}}</c>.</summary>
    public static HttpRequestDefinition UseTokenRequest(string baseUrl, string variable = "token") =>
        HttpRequestDefinition.Create("Use token") with
        {
            Url = baseUrl + "/echo",
            Headers = [new KeyValueEntry("Authorization", "Bearer {{" + variable + "}}")],
        };

    /// <summary>Scenario 1: start, login, take the token, use it, assert on the echoed header, end.</summary>
    public static FlowDefinition LoginAndUse(string name, Guid login, Guid use, string expected = "Bearer abc") => Chain(
        name,
        Node(FlowNodeKind.Start, "Start"),
        Call("Login", login),
        Set("Take token", "token", FlowValueSources.Body, "data.echo.token"),
        Call("Use token", use),
        Check("Header", FlowValueSources.Body, "headers.Authorization", FlowOperators.Equal, expected),
        Node(FlowNodeKind.End, "End"));

    /// <summary>The sub-flow of scenario 11: input <c>user</c>, output <c>token</c>.</summary>
    public static FlowDefinition LoginSubFlow(Guid login) => Chain(
        "Login",
        Node(FlowNodeKind.Start, "Start"),
        Call("Login", login),
        Set("Take token", "token", FlowValueSources.Body, "data.echo.token"),
        Node(FlowNodeKind.End, "End")) with
    {
        Inputs = [new FlowInput("user", null)],
        Outputs = [new FlowOutput("token")],
    };

    /// <summary>The caller of scenario 11: maps <c>user</c>, renames <c>token</c> to <c>authToken</c> and sends it.</summary>
    public static FlowDefinition Caller(Guid loginFlow, Guid use) => Chain(
        "Caller",
        Node(FlowNodeKind.Start, "Start"),
        Node(FlowNodeKind.Flow, "Log in", n => n with
        {
            FlowId = loginFlow,
            Inputs = [new FlowAssignment("user", FlowValueSources.Text, "alice")],
            Outputs = [new FlowOutputMapping("token", "authToken")],
        }),
        Call("Use token", use),
        Node(FlowNodeKind.End, "End"));

    /// <summary>Writes requests and flows to a workspace through the file stores.</summary>
    public sealed class Writer(string root)
    {
        private readonly FileCollectionStore _collections = new(root);
        private readonly FileRequestStore _requests = new(root);
        private Guid? _folder;

        /// <summary>Saves a request in the <c>Col</c> folder and returns its id.</summary>
        public async Task<Guid> RequestAsync(HttpRequestDefinition request, CancellationToken ct)
        {
            if (_folder is null)
            {
                var folder = FolderDefinition.Create("Col");
                await _collections.SaveFolderAsync(folder, null, ct);
                _folder = folder.Id;
            }

            await _requests.SaveAsync(request, ct);
            await _collections.MoveAsync(request.Id, _folder.Value, ct);
            return request.Id;
        }

        /// <summary>Saves a flow.</summary>
        public Task FlowAsync(FlowDefinition flow, CancellationToken ct) => new FileFlowStore(root).SaveAsync(flow, ct);

        /// <summary>Deletes a flow.</summary>
        public Task DeleteFlowAsync(Guid id, CancellationToken ct) => new FileFlowStore(root).DeleteAsync(id, ct);
    }
}
