using Yaapic.Core.Ai;
using Yaapic.Core.Secrets;
using Yaapic.Domain.Http;

namespace Yaapic.Core.Tests.Ai;

public class AiRedactorTests
{
    private sealed class Fake : ISecretRedactor
    {
        public string Redact(string text) => text.Replace("hunter2", SecretMask.Value, StringComparison.Ordinal);
    }

    private static AiRedactor Make() => new(new Fake());

    [Theory]
    [InlineData("Authorization", true)]
    [InlineData("proxy-authorization", true)]
    [InlineData("COOKIE", true)]
    [InlineData("Set-Cookie", true)]
    [InlineData("X-Auth-Token", true)]
    [InlineData("client_secret", true)]
    [InlineData("password", true)]
    [InlineData("passwd", true)]
    [InlineData("X-Api-Key", true)]
    [InlineData("apikey", true)]
    [InlineData("api_key", true)]
    [InlineData("sessionId", true)]
    [InlineData("X-Signature", true)]
    [InlineData("Accept", false)]
    public void Sensitive_names(string name, bool expected) => Assert.Equal(expected, AiRedactor.IsSensitiveName(name));

    [Fact]
    public void Pairs()
    {
        var r = Make();
        var n = 0;
        Assert.Equal(AiRedactor.Mask, r.RedactPair(new("Authorization", "Bearer x"), ref n).Value);
        Assert.Equal("{{token}}", r.RedactPair(new("X-Token", "{{token}}"), ref n).Value);
        Assert.Equal("json", r.RedactPair(new("Accept", "json"), ref n).Value);
        Assert.Equal(1, n);
    }

    [Fact]
    public void Auth_secrets_masked_and_templates_kept()
    {
        var r = Make();
        var n = 0;
        var auth = RequestAuth.None with { Kind = AuthKind.Basic, Username = "bob", Password = "pw", Token = "{{t}}", Value = "v" };
        auth = auth with
        {
            OAuth2 = OAuth2Settings.Default with { ClientSecret = "cs", Password = "{{p}}", TokenUrl = "https://t" },
            Jwt = JwtSettings.Default with { Secret = "s", PrivateKey = "k" },
            AwsV4 = AwsV4Settings.Default with { AccessKeyId = "AK", SecretAccessKey = "sk", SessionToken = "st" },
        };
        var o = r.RedactAuth(auth, ref n);
        Assert.Equal("bob", o.Username);
        Assert.Equal(AiRedactor.Mask, o.Password);
        Assert.Equal("{{t}}", o.Token);
        Assert.Equal(AiRedactor.Mask, o.Value);
        Assert.Equal(AiRedactor.Mask, o.OAuth2!.ClientSecret);
        Assert.Equal("{{p}}", o.OAuth2.Password);
        Assert.Equal("https://t", o.OAuth2.TokenUrl);
        Assert.Equal(AiRedactor.Mask, o.Jwt!.Secret);
        Assert.Equal(AiRedactor.Mask, o.Jwt.PrivateKey);
        Assert.Equal("AK", o.AwsV4!.AccessKeyId);
        Assert.Equal(AiRedactor.Mask, o.AwsV4.SecretAccessKey);
        Assert.Equal(AiRedactor.Mask, o.AwsV4.SessionToken);
        Assert.Equal(7, n);
    }

    [Fact]
    public void Text_shapes_and_exact_count()
    {
        var r = Make();
        var n = 0;
        var text = "{\"a\":\"hunter2\",\"j\":\"eyJhbGci.eyJzdWIi.sig\",\"h\":\"Bearer abcdefgh12345\","
            + "\"k\":\"-----BEGIN RSA PRIVATE KEY-----\\nAAA\n-----END RSA PRIVATE KEY-----\",\"t\":\"{{eyJa.b.c}}\"}";
        var o = r.RedactText(text, ref n);
        Assert.Equal(4, n);
        Assert.DoesNotContain("hunter2", o);
        Assert.DoesNotContain("eyJhbGci", o);
        Assert.Contains("Bearer <redacted>", o);
        Assert.DoesNotContain("AAA", o);
        Assert.Contains("{{eyJa.b.c}}", o);
    }
}
