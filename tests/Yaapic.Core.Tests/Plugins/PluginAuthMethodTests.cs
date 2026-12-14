using System.Text;
using System.Text.Json;
using Yaapic.Core.Auth;
using Yaapic.Core.CodeGeneration;
using Yaapic.Core.Http;
using Yaapic.Core.Import;
using Yaapic.Core.Plugins;
using Yaapic.Core.Plugins.Adapters;
using Yaapic.Core.Plugins.Catalog;
using Yaapic.Core.Plugins.Manifest;
using Yaapic.Core.Plugins.Packages;
using Yaapic.Core.Plugins.Runtime;
using Yaapic.Core.Plugins.State;
using Yaapic.Core.Plugins.Storage;
using Yaapic.Core.Secrets;
using Yaapic.Core.Updates;
using Yaapic.Core.Variables;
using Yaapic.Domain.Http;
using Yaapic.TestDoubles;

namespace Yaapic.Core.Tests.Plugins;

public class PluginAuthMethodTests
{
    private sealed class JsonYaml : IYamlTreeReader
    {
        public DataNode Parse(string yaml) => DataNodeJson.Parse(yaml);
    }

    private const string Id = "com.example.acme";

    private readonly FakePluginRuntime _runtime = new();

    private async Task<PluginAuthMethod> MethodAsync(bool enabled = true)
    {
        const string manifest = $$"""
            { "apiVersion": 1, "id": "{{Id}}", "name": "Acme", "version": "1.0.0", "publisher": "P",
              "engines": { "yaapic": ">=0.1.0" },
              "runtime": { "language": "javascript", "entry": "main.js" },
              "contributes": { "authMethods": [{ "id": "hmac", "name": "HMAC", "function": "sign", "fields": [
                { "name": "key", "label": "Key", "kind": "secret" },
                { "name": "alg", "label": "Alg", "default": "sha256" }] }] } }
            """;
        var package = new PluginPackage([
            new PluginFile("plugin.yaml", Encoding.UTF8.GetBytes(manifest)),
            new PluginFile("main.js", Encoding.UTF8.GetBytes("// source")),
        ]);
        var folders = new InMemoryPluginFolderStore();
        folders.Folders.Add(new PluginFolder(PluginLocation.User, Id, folders.PathOf(PluginLocation.User, Id), package, []));
        var state = new InMemoryPluginStateStore
        {
            Approvals = enabled
                ? [new PluginApproval($"user/{Id}", "1.0.0", PluginContentHash.Compute(package.Files), [], true, DateTimeOffset.UnixEpoch)]
                : [],
        };
        var catalog = new PluginCatalog(folders, state, new PluginManifestParser(new JsonYaml()), new AppInfo(AppVersion.Parse("0.6.0")), () => null);
        var runner = new PluginCallRunner(
            _runtime,
            new FakeHttpTransport((_, _) => Task.FromResult(SendResult.Fail(SendFailureKind.Unknown, "x"))),
            new FixedSecretRedactor([]),
            new ManualTimeProvider(DateTimeOffset.UnixEpoch),
            (_, _) => { });
        var contributions = new PluginContributions(catalog, runner);
        await catalog.ReloadAsync(TestContext.Current.CancellationToken);
        return new PluginAuthMethod(contributions, runner);
    }

    private static ResolvedRequest Request(string? body = null, IReadOnlyList<KeyValueEntry>? fields = null, ResolvedPart[]? parts = null) =>
        new(HttpMethodKind.Post, "https://x.test/a?b=1#f", [new KeyValueEntry("X-Sig", "old"), new KeyValueEntry("X-Keep", "k")], body, "text/plain", [], parts)
        {
            PendingAuth = new ResolvedAuth(AuthKind.Plugin, "", "", null, null, null, new ResolvedPluginAuth(Id, "hmac", fields ?? [])),
        };

    private Task<AuthenticationResult> ApplyAsync(PluginAuthMethod method, ResolvedRequest request, CancellationToken ct = default) =>
        method.ApplyAsync(request with { PendingAuth = null }, request.PendingAuth!, ct);

    private JsonElement Input() => JsonDocument.Parse(_runtime.Calls[^1].InputJson).RootElement;

    [Fact]
    public async Task Returned_headers_replace_existing_ones_and_query_pairs_are_appended()
    {
        var method = await MethodAsync();
        _runtime.Returns("sign", """{"headers":[{"name":"x-sig","value":"new"},{"name":"X-Extra","value":"e"}],"query":[{"name":"sig","value":"a b&c"}]}""");

        var result = await ApplyAsync(method, Request(), TestContext.Current.CancellationToken);

        var request = result.Request!;
        Assert.Equal([("X-Keep", "k"), ("x-sig", "new"), ("X-Extra", "e")], request.Headers.Select(h => (h.Key, h.Value)));
        Assert.Equal("https://x.test/a?b=1&sig=a%20b%26c#f", request.Url);
        Assert.Equal(PluginCallKind.Auth, _runtime.Calls[^1].Kind);
    }

    [Fact]
    public async Task Manifest_defaults_and_extra_saved_fields_reach_the_plugin()
    {
        var method = await MethodAsync();
        _runtime.Returns("sign", "{}");

        await ApplyAsync(method, Request(fields: [new KeyValueEntry("key", "s3"), new KeyValueEntry("legacy", "L")]), TestContext.Current.CancellationToken);

        var fields = Input().GetProperty("fields");
        Assert.Equal("s3", fields.GetProperty("key").GetString());
        Assert.Equal("sha256", fields.GetProperty("alg").GetString());
        Assert.Equal("L", fields.GetProperty("legacy").GetString());
        var req = Input().GetProperty("request");
        Assert.Equal("POST", req.GetProperty("method").GetString());
        Assert.Equal("https://x.test/a?b=1#f", req.GetProperty("url").GetString());
        Assert.Equal("X-Sig", req.GetProperty("headers")[0].GetProperty("name").GetString());
    }

    [Fact]
    public async Task The_body_is_passed_truncated_or_null()
    {
        var method = await MethodAsync();
        _runtime.Returns("sign", "{}");

        await ApplyAsync(method, Request("hello"), TestContext.Current.CancellationToken);
        Assert.Equal("hello", Input().GetProperty("request").GetProperty("body").GetString());
        Assert.False(Input().GetProperty("request").GetProperty("bodyTruncated").GetBoolean());

        await ApplyAsync(method, Request(new string('a', 1024 * 1024 + 1)), TestContext.Current.CancellationToken);
        Assert.Equal(JsonValueKind.Null, Input().GetProperty("request").GetProperty("body").ValueKind);
        Assert.True(Input().GetProperty("request").GetProperty("bodyTruncated").GetBoolean());

        await ApplyAsync(method, Request(parts: [new ResolvedPart("a", "1", null)]), TestContext.Current.CancellationToken);
        Assert.Equal(JsonValueKind.Null, Input().GetProperty("request").GetProperty("body").ValueKind);

        await ApplyAsync(method, Request() with { BodyFilePath = "/f" }, TestContext.Current.CancellationToken);
        Assert.Equal(JsonValueKind.Null, Input().GetProperty("request").GetProperty("body").ValueKind);
        Assert.False(Input().GetProperty("request").GetProperty("bodyTruncated").GetBoolean());
    }

    [Fact]
    public async Task A_missing_or_disabled_plugin_fails()
    {
        var method = await MethodAsync(enabled: false);

        var result = await ApplyAsync(method, Request(), TestContext.Current.CancellationToken);

        Assert.Null(result.Request);
        Assert.Contains(Id, result.ErrorMessage, StringComparison.Ordinal);
        Assert.Empty(_runtime.Calls);
    }

    [Fact]
    public async Task A_plugin_error_or_failed_call_fails_the_send()
    {
        var method = await MethodAsync();

        _runtime.Returns("sign", """{"error":"bad key"}""");
        var result = await ApplyAsync(method, Request(), TestContext.Current.CancellationToken);
        Assert.Null(result.Request);
        Assert.Contains("bad key", result.ErrorMessage, StringComparison.Ordinal);

        _runtime.When("sign", new PluginCallResult(PluginCallStatus.Failed, null, "boom", [], TimeSpan.Zero));
        result = await ApplyAsync(method, Request(), TestContext.Current.CancellationToken);
        Assert.Contains("boom", result.ErrorMessage, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("""{"headers":[{"name":"Bad Name","value":"v"}]}""")]
    [InlineData("""{"headers":[{"name":"","value":"v"}]}""")]
    [InlineData("""{"headers":[{"name":"X-A","value":"a\r\nX-B: b"}]}""")]
    [InlineData("""{"headers":[{"name":"X-A","value":"a\nb"}]}""")]
    public async Task Invalid_headers_are_refused(string json)
    {
        var method = await MethodAsync();
        _runtime.Returns("sign", json);

        var result = await ApplyAsync(method, Request(), TestContext.Current.CancellationToken);

        Assert.Null(result.Request);
        Assert.Contains("invalid header", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task A_canceled_send_throws()
    {
        var method = await MethodAsync();
        _runtime.Returns("sign", "{}");
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(() => ApplyAsync(method, Request(), cts.Token));
    }

    [Fact]
    public void An_unresolved_field_variable_is_reported_and_the_auth_is_pending()
    {
        var definition = HttpRequestDefinition.Create("r") with
        {
            Url = "https://x.test",
            Auth = RequestAuth.None with { Kind = AuthKind.Plugin, Plugin = new PluginAuthSettings(Id, "hmac", [new KeyValueEntry("key", "{{nope}}")]) },
        };

        var resolved = RequestResolver.Resolve(definition, new EmptyVariables());

        Assert.Equal(["nope"], resolved.Unresolved);
        Assert.Equal(AuthKind.Plugin, resolved.PendingAuth!.Kind);
        Assert.Equal("hmac", resolved.PendingAuth.Plugin!.MethodId);
    }

    [Fact]
    public async Task A_handshake_through_the_authenticator_is_signed()
    {
        var method = await MethodAsync();
        _runtime.Returns("sign", """{"headers":[{"name":"X-Signed","value":"1"}]}""");
        var authenticator = new RequestAuthenticator([method]);

        var result = await authenticator.AuthenticateAsync(Request(), TestContext.Current.CancellationToken);

        Assert.Contains(result.Request!.Headers, h => h.Key == "X-Signed");
        Assert.Null(result.Request.PendingAuth);
    }

    [Fact]
    public async Task The_sender_sends_the_signed_request()
    {
        var method = await MethodAsync();
        _runtime.Returns("sign", """{"headers":[{"name":"X-Signed","value":"1"}]}""");
        var transport = new FakeHttpTransport((_, _) => Task.FromResult(SendResult.Fail(SendFailureKind.Unknown, "x")));
        var sender = new RequestSender(transport, RequestAuthenticator.CreateDefault(transport, null!, TimeProvider.System, method));

        var definition = HttpRequestDefinition.Create("r") with
        {
            Url = "https://x.test",
            Auth = RequestAuth.None with { Kind = AuthKind.Plugin, Plugin = new PluginAuthSettings(Id, "hmac", []) },
        };

        await sender.SendAsync(definition, (Yaapic.Domain.Environments.EnvironmentDefinition?)null, TestContext.Current.CancellationToken);

        Assert.Contains(transport.Requests.Single().Headers, h => h.Key == "X-Signed");
    }

    [Fact]
    public void Code_generation_notes_that_the_plugin_signature_is_not_reproduced()
    {
        var code = CodeRequestFactory.From(Request());

        Assert.Equal($"Signed by the plugin {Id}; not reproduced.", code.AuthNote);
    }

    private sealed class EmptyVariables : IVariableSource
    {
        public bool TryGet(string name, out string value)
        {
            value = "";
            return false;
        }
    }
}
