using Yaapic.Core.Ai;
using Yaapic.Core.Import;
using Yaapic.Core.Import.Curl;
using Yaapic.Core.Secrets;
using Yaapic.Domain.Http;

namespace Yaapic.Core.Tests.Ai;

public class AiRequestGeneratorTests
{
    private sealed class NoSecrets : ISecretRedactor
    {
        public string Redact(string text) => text;
    }

    private static AiRequestGenerator Make() => new(new AiContextBuilder(new AiRedactor(new NoSecrets())));

    [Fact]
    public void CurlWithHeadersAndJsonBodyMatchesTheImporter()
    {
        const string cmd = "curl -X POST https://a.test/users -H 'Content-Type: application/json' -d '{\"a\":1}'";

        Assert.True(Make().TryLocal("  " + cmd + "\n", out var request, out var notes));

        var expected = Assert.Single(new CurlImporter().Import(ImportInput.FromText("cmd.sh", cmd), ImportContext.Create()).UnfiledRequests);
        Assert.NotNull(request);
        Assert.Equal(expected.Name, request.Name);
        Assert.Equal(expected.Url, request.Url);
        Assert.Equal(expected.Headers, request.Headers);
        Assert.Equal(expected.Body, request.Body);
        Assert.Equal(HttpMethodKind.Post, request.Method);
        Assert.Empty(notes);
    }

    [Theory]
    [InlineData("curl https://a.test\ncurl https://b.test")]
    [InlineData("curl 'https://a.test")]
    [InlineData("curl -X POST")]
    [InlineData("list the users of my API")]
    [InlineData("curling https://a.test")]
    public void NotASingleCurlCommandIsNotLocal(string text)
    {
        Assert.False(Make().TryLocal(text, out var request, out var notes));
        Assert.Null(request);
        Assert.Empty(notes);
    }

    [Fact]
    public void PartsHoldRedactedTextAndVariableNamesOnly()
    {
        const string jwt = "eyJhbGciOi.eyJzdWIiOjF9.c2ln";

        var parts = Make().Parts($"call it with {jwt}", ["token", "host", "host"]);

        Assert.Equal(2, parts.Count);
        Assert.Equal(AiContextKind.UserText, parts[0].Kind);
        Assert.DoesNotContain(jwt, parts[0].Text, StringComparison.Ordinal);
        Assert.Equal(1, parts[0].Redactions);
        Assert.Equal(AiContextKind.Variables, parts[1].Kind);
        Assert.Equal("host\ntoken", parts[1].Text.ReplaceLineEndings("\n"));
    }

    [Fact]
    public void TooLongTextIsRefused()
    {
        var ex = Assert.Throws<ArgumentException>(() => Make().Parts(new string('a', AiRequestGenerator.MaxTextLength + 1), []));
        Assert.StartsWith("The text is too long to send (over 200 000 characters).", ex.Message, StringComparison.Ordinal);
        Assert.Single(Make().Parts(new string('a', AiRequestGenerator.MaxTextLength), []), p => p.Kind == AiContextKind.UserText);
    }
}
