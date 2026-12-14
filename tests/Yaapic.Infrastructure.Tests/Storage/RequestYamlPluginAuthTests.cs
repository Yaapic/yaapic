using Yaapic.Domain.Http;
using Yaapic.Infrastructure.Storage;

namespace Yaapic.Infrastructure.Tests.Storage;

public sealed class RequestYamlPluginAuthTests
{
    private const string Header = "version: 1\nid: 6f1c2a3b-4d5e-4f60-8172-93a4b5c6d7e8\nmethod: GET\n";

    private static RequestAuth PluginAuth(params KeyValueEntry[] fields) =>
        RequestAuth.None with { Kind = AuthKind.Plugin, Plugin = new PluginAuthSettings("acme.hmac", "sign", fields) };

    private static RequestAuth ReadAuth(string authYaml) => RequestYamlSerializer.Deserialize(Header + authYaml).Auth;

    [Fact]
    public void RoundTripKeepsFieldOrderAndVariables()
    {
        var auth = PluginAuth(new KeyValueEntry("zeta", "{{secret}}"), new KeyValueEntry("alpha", "a: 'b'"), new KeyValueEntry("mid", ""));
        var back = RequestYamlSerializer.Deserialize(RequestYamlSerializer.Serialize(HttpRequestDefinition.Create("r") with { Auth = auth })).Auth;
        Assert.Equal(AuthKind.Plugin, back.Kind);
        Assert.Equal("acme.hmac", back.Plugin!.PluginId);
        Assert.Equal("sign", back.Plugin.MethodId);
        Assert.Equal(auth.Plugin!.Fields, back.Plugin.Fields);
    }

    [Fact]
    public void ExactYamlText()
    {
        var yaml = RequestYamlSerializer.Serialize(HttpRequestDefinition.Create("r") with { Auth = PluginAuth(new KeyValueEntry("key", "{{k}}")) });
        Assert.Contains("  type: plugin\n", yaml);
        Assert.Contains("  plugin:\n    id: acme.hmac\n    method: sign\n    fields:\n      key: '{{k}}'\n", yaml.Replace("\"{{k}}\"", "'{{k}}'"));
    }

    [Fact]
    public void EmptyFieldsAreWrittenAsEmptyMapping()
    {
        var yaml = RequestYamlSerializer.Serialize(HttpRequestDefinition.Create("r") with { Auth = PluginAuth() });
        Assert.Contains("fields: {}", yaml);
        Assert.Empty(RequestYamlSerializer.Deserialize(yaml).Auth.Plugin!.Fields);
    }

    [Fact]
    public void OtherKindsWriteNoPluginSection() =>
        Assert.DoesNotContain("plugin", RequestYamlSerializer.Serialize(HttpRequestDefinition.Create("r")));

    [Theory]
    [InlineData("auth:\n  type: plugin\n")]
    [InlineData("auth:\n  type: plugin\n  plugin:\n    method: sign\n")]
    [InlineData("auth:\n  type: plugin\n  plugin:\n    id: ''\n    method: sign\n")]
    [InlineData("auth:\n  type: plugin\n  plugin:\n    id: a\n    method: ''\n")]
    public void MissingSectionOrEmptyIdReadsAsNone(string yaml) => Assert.Equal(RequestAuth.None, ReadAuth(yaml));

    [Fact]
    public void UnknownKeysAreIgnored()
    {
        var auth = ReadAuth("auth:\n  type: plugin\n  plugin:\n    id: a\n    method: m\n    extra: 1\n    fields:\n      k: v\n");
        Assert.Equal("a", auth.Plugin!.PluginId);
        Assert.Equal([new KeyValueEntry("k", "v")], auth.Plugin.Fields);
    }
}
