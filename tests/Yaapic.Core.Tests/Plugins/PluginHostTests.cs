using System.Text;
using Yaapic.Core.Plugins.Permissions;
using Yaapic.Core.Plugins.Runtime;
using Yaapic.Domain.Http;
using Yaapic.Localization;
using Yaapic.TestDoubles;

namespace Yaapic.Core.Tests.Plugins;

public class PluginHostTests
{
    private readonly ManualTimeProvider _clock = new(DateTimeOffset.UnixEpoch);
    private readonly List<string> _denied = [];
    private FakeHttpTransport _transport = Transport(200, []);

    private static FakeHttpTransport Transport(int status, byte[] body) =>
        new((_, _) => Task.FromResult(SendResult.Success(new HttpResponseData(status, "", [new KeyValueEntry("X", "1")], body, TimeSpan.Zero, ""))));

    private PluginHost Host(PluginCallKind kind = PluginCallKind.Auth, string[]? granted = null, PluginLimits? limits = null)
    {
        var patterns = (granted ?? ["api.example.com"]).Select(t =>
        {
            Assert.True(HostPattern.TryParse(t, out var p, out _));
            return p!;
        }).ToList();
        return new PluginHost("p", kind, new PluginNetworkPolicy(patterns), limits ?? PluginLimits.For(kind), _transport, _clock, CancellationToken.None, _denied.Add);
    }

    private static PluginHttpRequest Get(string url = "https://api.example.com/x", string method = "GET") => new(method, url, [], null);

    [Fact]
    public void Hashes_match_known_vectors()
    {
        var host = Host();
        Assert.Equal("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", host.Hash("SHA256", "abc"));
        Assert.StartsWith("ddaf35a193617aba", host.Hash("sha512", "abc"));
        Assert.Equal(Strings.PluginHostUnknownHash("md5"), Assert.Throws<PluginHostException>(() => host.Hash("md5", "a")).Message);
    }

    [Fact]
    public void Hmac_matches_rfc4231_case_2()
    {
        var host = Host();
        Assert.Equal("5bdcc146bf60754e6a042426089575c75a003f089d2739839dec58b964ec3843", host.Hmac("sha256", "Jefe", "what do ya want for nothing?", false));
        Assert.StartsWith("164b7a7bfcf819e2e395fbe73b56e0a3", host.Hmac("sha512", "Jefe", "what do ya want for nothing?", false));
        Assert.Equal(Convert.ToBase64String(Convert.FromHexString("5bdcc146bf60754e6a042426089575c75a003f089d2739839dec58b964ec3843")),
            host.Hmac("sha256", "Jefe", "what do ya want for nothing?", true));
        Assert.Equal(40, host.Hmac("sha1", "k", "d", false).Length);
        Assert.Throws<PluginHostException>(() => host.Hmac("md5", "k", "d", false));
    }

    [Fact]
    public void Base64_round_trips_and_rejects_invalid_text()
    {
        var host = Host();
        Assert.Equal("w6lh", host.Base64Encode("éa"));
        Assert.Equal("éa", host.Base64Decode("w6lh"));
        Assert.Equal(Strings.PluginHostBadBase64, Assert.Throws<PluginHostException>(() => host.Base64Decode("!!")).Message);
    }

    [Fact]
    public void Uuid_and_clock()
    {
        var host = Host();
        Assert.True(Guid.TryParseExact(host.NewUuid(), "D", out _));
        _clock.Advance(TimeSpan.FromMilliseconds(1500));
        Assert.Equal(1500, host.NowMilliseconds());
    }

    [Fact]
    public void Send_is_refused_outside_auth()
    {
        var ex = Assert.Throws<PluginHostException>(() => Host(PluginCallKind.Export).Send(Get()));
        Assert.Equal(Strings.PluginHostAuthOnly, ex.Message);
        Assert.Empty(_transport.Requests);
    }

    [Fact]
    public void Denied_host_raises_the_callback_and_skips_the_transport()
    {
        var ex = Assert.Throws<PluginHostException>(() => Host().Send(Get("https://evil.example.org/")));
        Assert.Equal(Strings.PluginNetDenied("evil.example.org"), ex.Message);
        Assert.Single(_denied);
        Assert.Empty(_transport.Requests);
    }

    [Fact]
    public void Http_to_a_remote_host_is_refused()
    {
        Assert.Throws<PluginHostException>(() => Host().Send(Get("http://api.example.com/")));
        Assert.Empty(_transport.Requests);
    }

    [Fact]
    public void Unknown_method_is_refused()
    {
        Assert.Throws<PluginHostException>(() => Host().Send(Get(method: "TRACE")));
    }

    [Fact]
    public void The_eleventh_call_is_refused()
    {
        var host = Host();
        for (var i = 0; i < 10; i++)
        {
            host.Send(Get());
        }

        var ex = Assert.Throws<PluginHostException>(() => host.Send(Get()));
        Assert.Equal(Strings.PluginHostTooManyCalls(10), ex.Message);
        Assert.Equal(10, _transport.Requests.Count);
    }

    [Fact]
    public void Request_does_not_follow_redirects_and_moves_the_content_type()
    {
        _transport = Transport(302, []);
        var response = Host().Send(new PluginHttpRequest("post", "https://api.example.com/t", [new KeyValueEntry("content-type", "application/json"), new KeyValueEntry("A", "b")], "{}"));

        var sent = Assert.Single(_transport.Requests);
        Assert.False(sent.FollowRedirects);
        Assert.Equal(HttpMethodKind.Post, sent.Method);
        Assert.Equal("application/json", sent.BodyContentType);
        Assert.Equal("A", Assert.Single(sent.Headers).Key);
        Assert.Equal(302, response.Status);
    }

    [Fact]
    public void Body_is_cut_at_five_mebibytes()
    {
        _transport = Transport(200, new byte[PluginLimits.MaxHttpBodyBytes + 1].Select(_ => (byte)'a').ToArray());
        var response = Host().Send(Get());
        Assert.True(response.Truncated);
        Assert.Equal(PluginLimits.MaxHttpBodyBytes, Encoding.UTF8.GetByteCount(response.Body));

        _transport = Transport(200, "ok"u8.ToArray());
        var small = Host().Send(Get());
        Assert.False(small.Truncated);
        Assert.Equal("ok", small.Body);
    }

    [Fact]
    public void Timeout_is_the_remaining_time_rounded_up()
    {
        var host = Host();
        _clock.Advance(TimeSpan.FromSeconds(3.5));
        host.Send(Get());
        Assert.Equal(7, _transport.Requests[0].TimeoutSeconds);

        _clock.Advance(TimeSpan.FromSeconds(20));
        host.Send(Get());
        Assert.Equal(1, _transport.Requests[1].TimeoutSeconds);
    }

    [Fact]
    public void Transport_failure_has_a_message()
    {
        _transport = new FakeHttpTransport((_, _) => Task.FromResult(SendResult.Fail(SendFailureKind.ConnectionFailed, "boom")));
        var ex = Assert.Throws<PluginHostException>(() => Host().Send(Get()));
        Assert.Equal(Strings.PluginHostRequestFailed("https://api.example.com/x", "boom"), ex.Message);
    }
}
