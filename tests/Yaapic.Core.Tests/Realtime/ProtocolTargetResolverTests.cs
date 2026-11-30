using Yaapic.Core.Auth;
using Yaapic.Core.Realtime;
using Yaapic.Core.Variables;
using Yaapic.Domain.Environments;
using Yaapic.Domain.Http;
using Yaapic.TestDoubles;

namespace Yaapic.Core.Tests.Realtime;

public class ProtocolTargetResolverTests
{
    private static IVariableSource Env(params (string K, string V)[] vars) =>
        new EnvironmentVariableSource(EnvironmentDefinition.Create("e") with { Variables = [.. vars.Select(v => new KeyValueEntry(v.K, v.V))] });

    private static HttpRequestDefinition Req(RequestProtocol protocol, string url) =>
        HttpRequestDefinition.Create("r", protocol) with { Url = url };

    private static Task<ProtocolTargetResult> Run(HttpRequestDefinition r, FakeRequestAuthenticator? auth = null, params (string K, string V)[] vars) =>
        ProtocolTargetResolver.ResolveAsync(r, Env(vars), auth ?? new FakeRequestAuthenticator(), CancellationToken.None);

    [Theory]
    [InlineData(RequestProtocol.WebSocket, "ws://a/x", "ws://a/x")]
    [InlineData(RequestProtocol.WebSocket, "WSS://a/x", "wss://a/x")]
    [InlineData(RequestProtocol.WebSocket, "http://a/x", "ws://a/x")]
    [InlineData(RequestProtocol.WebSocket, "https://a:8443/x", "wss://a:8443/x")]
    [InlineData(RequestProtocol.WebSocket, "a.test/x", "ws://a.test/x")]
    [InlineData(RequestProtocol.Sse, "https://a/x", "https://a/x")]
    [InlineData(RequestProtocol.Sse, "a.test", "http://a.test/")]
    [InlineData(RequestProtocol.SocketIo, "wss://a/", "wss://a/")]
    [InlineData(RequestProtocol.SocketIo, "http://a/", "http://a/")]
    [InlineData(RequestProtocol.SocketIo, "a.test", "http://a.test/")]
    [InlineData(RequestProtocol.Grpc, "grpc://a:50051", "http://a:50051/")]
    [InlineData(RequestProtocol.Grpc, "grpcs://a", "https://a/")]
    [InlineData(RequestProtocol.Grpc, "https://a", "https://a/")]
    [InlineData(RequestProtocol.Grpc, "a:50051", "http://a:50051/")]
    public async Task Schemes_are_normalized(RequestProtocol protocol, string url, string expected)
    {
        var result = await Run(Req(protocol, url));
        Assert.Equal(expected, result.Target?.Url.ToString());
    }

    [Theory]
    [InlineData(RequestProtocol.Sse, "ws://a", "SSE")]
    [InlineData(RequestProtocol.SocketIo, "ftp://a", "Socket.IO")]
    [InlineData(RequestProtocol.WebSocket, "ftp://a", "WebSocket")]
    [InlineData(RequestProtocol.Grpc, "ws://a", "gRPC")]
    [InlineData(RequestProtocol.WebSocket, "", "WebSocket")]
    public async Task Invalid_urls_fail(RequestProtocol protocol, string url, string name)
    {
        var result = await Run(Req(protocol, url));
        Assert.Null(result.Target);
        Assert.Contains(name, result.Error);
    }

    [Fact]
    public async Task Params_headers_and_basic_auth_are_applied()
    {
        var r = Req(RequestProtocol.WebSocket, "ws://a/x") with
        {
            QueryParams = [new("q", "1")],
            Headers = [new("X-A", "{{v}}")],
            Auth = RequestAuth.None with { Kind = AuthKind.Basic, Username = "u", Password = "p" },
        };
        var t = (await Run(r, vars: ("v", "val"))).Target!;
        Assert.Equal("ws://a/x?q=1", t.Url.ToString());
        Assert.Contains(new KeyValueEntry("X-A", "val"), t.Headers);
        Assert.Contains(new KeyValueEntry("Authorization", "Basic dTpw"), t.Headers);
    }

    [Fact]
    public async Task Bearer_and_api_key_are_applied()
    {
        var bearer = Req(RequestProtocol.Sse, "http://a") with { Auth = RequestAuth.None with { Kind = AuthKind.Bearer, Token = "t" } };
        Assert.Contains(new KeyValueEntry("Authorization", "Bearer t"), (await Run(bearer)).Target!.Headers);

        var header = Req(RequestProtocol.Sse, "http://a") with { Auth = RequestAuth.None with { Kind = AuthKind.ApiKey, Key = "K", Value = "V" } };
        Assert.Contains(new KeyValueEntry("K", "V"), (await Run(header)).Target!.Headers);

        var query = Req(RequestProtocol.Sse, "http://a") with
        {
            Auth = RequestAuth.None with { Kind = AuthKind.ApiKey, Key = "K", Value = "V", Location = ApiKeyLocation.Query },
        };
        Assert.Equal("http://a/?K=V", (await Run(query)).Target!.Url.ToString());
    }

    [Fact]
    public async Task Pending_authentication_goes_through_the_authenticator()
    {
        var auth = new FakeRequestAuthenticator((r, _) => Task.FromResult(AuthenticationResult.Success(r with { Headers = [.. r.Headers, new("Authorization", "Jwt x")] })));
        var r = Req(RequestProtocol.Grpc, "http://a") with { Auth = RequestAuth.None with { Kind = AuthKind.Jwt } };
        var result = await Run(r, auth);
        Assert.Single(auth.Requests);
        Assert.Equal(HttpMethodKind.Post, auth.Requests[0].Method);
        Assert.Contains(new KeyValueEntry("Authorization", "Jwt x"), result.Target!.Headers);
    }

    [Fact]
    public async Task Authentication_failure_is_reported()
    {
        var auth = new FakeRequestAuthenticator((_, _) => Task.FromResult(AuthenticationResult.Fail("nope")));
        var r = Req(RequestProtocol.WebSocket, "ws://a") with { Auth = RequestAuth.None with { Kind = AuthKind.OAuth2 } };
        var result = await Run(r, auth);
        Assert.Null(result.Target);
        Assert.Equal("nope", result.Error);
    }

    [Fact]
    public async Task Digest_is_refused()
    {
        var r = Req(RequestProtocol.SocketIo, "http://a") with { Auth = RequestAuth.None with { Kind = AuthKind.Digest } };
        var result = await Run(r);
        Assert.Contains("Socket.IO", result.Error);
    }

    [Fact]
    public async Task Unresolved_names_are_collected()
    {
        var r = Req(RequestProtocol.WebSocket, "ws://a/{{p}}") with { Headers = [new("X", "{{missing}}")] };
        var result = await Run(r, vars: ("p", "x"));
        Assert.Equal(["missing"], result.Target!.Unresolved);
    }

    [Theory]
    [InlineData(0, 30)]
    [InlineData(5, 5)]
    public async Task Timeout_defaults_to_thirty_seconds(int seconds, int expected)
    {
        var r = Req(RequestProtocol.Sse, "http://a") with { Settings = new(true, seconds) };
        Assert.Equal(TimeSpan.FromSeconds(expected), (await Run(r)).Target!.ConnectTimeout);
    }

    [Theory]
    [InlineData(RequestProtocol.Http)]
    [InlineData(RequestProtocol.Mqtt)]
    public async Task Http_and_mqtt_are_refused(RequestProtocol protocol) =>
        await Assert.ThrowsAsync<ArgumentException>(() => Run(Req(protocol, "http://a")));
}
