using Yaapic.Core.Plugins.Permissions;
using Yaapic.Localization;

namespace Yaapic.Core.Tests.Plugins;

public class PluginNetworkPolicyTests
{
    private static PluginNetworkPolicy Policy(params string[] patterns) =>
        new(patterns.Select(t =>
        {
            Assert.True(HostPattern.TryParse(t, out var p, out _));
            return p!;
        }).ToList());

    [Theory]
    [InlineData("https://api.example.com/x?y=1")]
    [InlineData("HTTPS://API.EXAMPLE.COM")]
    [InlineData("https://a.b.sso.example.com/token")]
    [InlineData("https://xn--bcher-kva.example/")]
    [InlineData("https://bücher.example/")]
    [InlineData("https://svc.test:8443/")]
    [InlineData("http://localhost:9000/")]
    [InlineData("http://127.0.0.1/")]
    [InlineData("http://[::1]:5000/")]
    public void Allowed(string url)
    {
        var policy = Policy("api.example.com", "*.sso.example.com", "bücher.example", "svc.test:8443", "localhost", "127.0.0.1", "[::1]");

        var d = policy.Check(url);

        Assert.True(d.IsAllowed);
        Assert.Null(d.Reason);
    }

    [Fact]
    public void Relative_url_is_refused()
    {
        var d = Policy("a.com").Check("/path");

        Assert.False(d.IsAllowed);
        Assert.Equal(Strings.PluginNetNotAbsolute("/path"), d.Reason);
    }

    [Theory]
    [InlineData("http://a.com/")]
    [InlineData("ftp://a.com/")]
    [InlineData("http://localhost.evil.com/")]
    public void Only_https_except_loopback(string url)
    {
        var d = Policy("a.com", "localhost.evil.com", "localhost").Check(url);

        Assert.False(d.IsAllowed);
        Assert.Equal(Strings.PluginNetHttpsOnly(url), d.Reason);
    }

    [Theory]
    [InlineData("https://other.com/", "other.com")]
    [InlineData("https://other.com:8443/", "other.com:8443")]
    [InlineData("https://a.com:444/", "a.com:444")]
    [InlineData("https://sso.example.com/", "sso.example.com")]
    public void Not_granted(string url, string shown)
    {
        var d = Policy("a.com:443", "*.sso.example.com").Check(url);

        Assert.False(d.IsAllowed);
        Assert.Equal(Strings.PluginNetDenied(shown), d.Reason);
    }

    [Fact]
    public void None_denies_everything()
    {
        Assert.False(PluginNetworkPolicy.None.Check("https://a.com/").IsAllowed);
        Assert.False(PluginNetworkPolicy.None.Check("http://localhost/").IsAllowed);
    }

    [Fact]
    public void NewHosts_keeps_declared_order_and_normalises()
    {
        var result = PluginNetworkPolicy.NewHosts(
            ["B.example.com", "API.example.com", "*.Cdn.com", "c.example.com:8080"],
            ["api.EXAMPLE.com", "c.example.com"]);

        Assert.Equal(["b.example.com", "*.cdn.com", "c.example.com:8080"], result);
    }

    [Fact]
    public void NewHosts_empty_when_all_granted()
    {
        Assert.Empty(PluginNetworkPolicy.NewHosts(["a.com"], ["A.com"]));
    }
}
