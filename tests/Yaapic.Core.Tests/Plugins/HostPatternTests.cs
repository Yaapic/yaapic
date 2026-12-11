using Yaapic.Core.Plugins.Permissions;
using Yaapic.Localization;

namespace Yaapic.Core.Tests.Plugins;

public class HostPatternTests
{
    private static HostPattern Parse(string text)
    {
        Assert.True(HostPattern.TryParse(text, out var p, out var error), error);
        return p!;
    }

    private static string Error(string text)
    {
        Assert.False(HostPattern.TryParse(text, out var p, out var error));
        Assert.Null(p);
        return error!;
    }

    [Theory]
    [InlineData("API.Example.com", "api.example.com", "api.example.com", false, null, false)]
    [InlineData("api.example.com:8443", "api.example.com:8443", "api.example.com", false, 8443, false)]
    [InlineData("*.Example.com", "*.example.com", "example.com", true, null, false)]
    [InlineData("*.example.com:443", "*.example.com:443", "example.com", true, 443, false)]
    [InlineData("10.0.0.1", "10.0.0.1", "10.0.0.1", false, null, true)]
    [InlineData("10.0.0.1:80", "10.0.0.1:80", "10.0.0.1", false, 80, true)]
    [InlineData("[::1]", "[::1]", "::1", false, null, true)]
    [InlineData("[::1]:8080", "[::1]:8080", "::1", false, 8080, true)]
    [InlineData("localhost", "localhost", "localhost", false, null, false)]
    [InlineData("bücher.example", "xn--bcher-kva.example", "xn--bcher-kva.example", false, null, false)]
    public void Accepted_forms(string text, string normalised, string host, bool wildcard, int? port, bool ip)
    {
        var p = Parse(text);

        Assert.Equal(new HostPattern(normalised, host, wildcard, port, ip), p);
    }

    [Theory]
    [InlineData("", "empty")]
    [InlineData("  ", "empty")]
    [InlineData("*", "empty")]
    [InlineData("a.*.com", "wildcard")]
    [InlineData("api.*", "wildcard")]
    [InlineData("*.*.com", "wildcard")]
    [InlineData("*.com", "labels")]
    [InlineData("https://a.com", "scheme")]
    [InlineData("a.com/path", "scheme")]
    [InlineData("a.com?x=1", "scheme")]
    [InlineData("u@a.com", "scheme")]
    [InlineData("a b.com", "scheme")]
    [InlineData("a.com:0", "port")]
    [InlineData("a.com:65536", "port")]
    [InlineData("a.com:x", "port")]
    [InlineData("a.com:", "port")]
    [InlineData("[::1]:99999", "port")]
    [InlineData("::1", "invalid")]
    [InlineData("[::1", "invalid")]
    [InlineData("[nope]", "invalid")]
    [InlineData("a..com", "invalid")]
    [InlineData("*.1.2.3.4", "invalid")]
    public void Rejected_forms(string text, string kind)
    {
        var error = Error(text);

        var expected = kind switch
        {
            "empty" => Strings.PluginHostEmpty,
            "wildcard" => Strings.PluginHostWildcard(text.Trim()),
            "labels" => Strings.PluginHostWildcardLabels(text.Trim()),
            "scheme" => Strings.PluginHostScheme(text.Trim()),
            "port" => Strings.PluginHostPort(text.Trim()),
            _ => Strings.PluginHostInvalid(text.Trim()),
        };
        Assert.Equal(expected, error);
    }

    [Fact]
    public void Label_and_host_length_limits()
    {
        Assert.Equal(Strings.PluginHostInvalid(new string('a', 64) + ".com"), Error(new string('a', 64) + ".com"));
        var longHost = string.Join('.', Enumerable.Repeat(new string('a', 60), 5));
        Assert.Equal(Strings.PluginHostInvalid(longHost), Error(longHost));
    }

    [Fact]
    public void Exact_pattern_matches_only_the_host_case_insensitively()
    {
        var p = Parse("api.example.com");

        Assert.True(p.Matches("API.Example.com", 443));
        Assert.True(p.Matches("api.example.com", 8080));
        Assert.False(p.Matches("a.api.example.com", 443));
        Assert.False(p.Matches("example.com", 443));
    }

    [Fact]
    public void Wildcard_matches_any_depth_but_not_the_apex()
    {
        var p = Parse("*.api.example.com");

        Assert.True(p.Matches("a.api.example.com", 443));
        Assert.True(p.Matches("a.b.api.example.com", 443));
        Assert.False(p.Matches("api.example.com", 443));
        Assert.False(p.Matches("evilapi.example.com", 443));
    }

    [Fact]
    public void Port_rules()
    {
        Assert.True(Parse("a.com:8443").Matches("a.com", 8443));
        Assert.False(Parse("a.com:8443").Matches("a.com", 443));
        Assert.True(Parse("a.com").Matches("a.com", 1234));
    }

    [Fact]
    public void Idn_and_ip_matching()
    {
        Assert.True(Parse("bücher.example").Matches("xn--bcher-kva.example", 443));
        Assert.True(Parse("xn--bcher-kva.example").Matches("BÜCHER.example", 443));
        Assert.True(Parse("[::1]").Matches("[::1]", 1));
        Assert.True(Parse("10.0.0.1").Matches("10.0.0.1", 1));
        Assert.False(Parse("10.0.0.1").Matches("10.0.0.2", 1));
        Assert.False(Parse("a.com").Matches("", 1));
    }
}
