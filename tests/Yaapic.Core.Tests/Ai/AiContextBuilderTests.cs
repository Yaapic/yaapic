using System.Text;
using Yaapic.Core.Ai;
using Yaapic.Core.Secrets;
using Yaapic.Domain.Collections;
using Yaapic.Domain.Http;
using Yaapic.Domain.Scripting;

namespace Yaapic.Core.Tests.Ai;

public class AiContextBuilderTests
{
    private sealed class Fake : ISecretRedactor
    {
        public string Redact(string text) => text.Replace("hunter2", SecretMask.Value, StringComparison.Ordinal);
    }

    private static AiContextBuilder Make() => new(new AiRedactor(new Fake()));

    private static HttpResponseData Response(byte[] body, params KeyValueEntry[] headers) =>
        new(200, "OK", headers, body, TimeSpan.FromMilliseconds(42), "https://x");

    [Fact]
    public void RequestRendersExactly()
    {
        var request = HttpRequestDefinition.Create("Get user") with
        {
            Method = HttpMethodKind.Post,
            Url = "{{host}}/users",
            QueryParams = [new("page", "1"), new("session", "abc", false)],
            Headers = [new("Authorization", "Bearer abcdefgh1234"), new("Accept", "application/json")],
            Auth = RequestAuth.None with { Kind = AuthKind.Basic, Username = "bob", Password = "pw" },
            Body = RequestBody.Raw(RawContentType.Json, "{\"a\":\"{{x}}\"}"),
            Scripts = new ScriptSet(new ScriptBlock(ScriptLanguage.JavaScript, "var a = 1;"), ScriptBlock.Empty),
        };

        var part = Make().ForRequest(request);

        const string expected = """
            Name: Get user
            Protocol: Http
            Method: POST
            URL: {{host}}/users
            Query:
            page: 1
            # session: <redacted>
            Headers:
            Authorization: <redacted>
            Accept: application/json
            Auth: Basic
              username: bob
              password: <redacted>
            Body (Raw):
            {"a":"{{x}}"}
            Pre-request script (JavaScript):
            var a = 1;
            Settings:
              timeout: 0 s
              redirects: follow
              http version: Default
            """;
        Assert.Equal(AiContextKind.Request, part.Kind);
        Assert.Equal(expected.ReplaceLineEndings(), part.Text.ReplaceLineEndings());
        Assert.Equal(3, part.Redactions);
        Assert.Contains("{{host}}", part.Text);
    }

    [Fact]
    public void FormFilePartsShowOnlyTheName()
    {
        var request = HttpRequestDefinition.Create("Up") with
        {
            Body = RequestBody.FormData([new("f", @"C:\private\data.bin", true, FormFieldKind.File), new("password", "p")]),
        };
        var text = Make().ForRequest(request).Text;
        Assert.Contains("f: [file: data.bin]", text);
        Assert.DoesNotContain("private", text);
        Assert.Contains("password: <redacted>", text);
    }

    [Fact]
    public void ExcerptIsCutOnACharacterBoundary()
    {
        var body = Encoding.UTF8.GetBytes("ab\u00e9cd"); // 'e acute' takes bytes 2 and 3
        var part = Make().ForResponse(Response(body), 3);
        Assert.Contains("Status: 200 OK", part.Text);
        Assert.Contains("Time: 42 ms", part.Text);
        Assert.Contains("Body:\nab\n[truncated, 6 bytes total]".ReplaceLineEndings(), part.Text.ReplaceLineEndings());
    }

    [Fact]
    public void BinaryBodyIsNotSent()
    {
        var part = Make().ForResponse(Response([0xFF, 0xFE, 0x00, 0x80, 0x81]), 100);
        Assert.Contains("[binary body, 5 bytes]", part.Text);
    }

    [Fact]
    public void ZeroExcerptSendsNoBody()
    {
        var part = Make().ForResponse(Response("hello"u8.ToArray(), new KeyValueEntry("Set-Cookie", "a=b")), 0);
        Assert.DoesNotContain("Body:", part.Text);
        Assert.DoesNotContain("hello", part.Text);
        Assert.Contains("Set-Cookie: <redacted>", part.Text);
        Assert.Equal(1, part.Redactions);
    }

    [Fact]
    public void ResponseBodyIsScrubbed()
    {
        var part = Make().ForResponse(Response("pw=hunter2"u8.ToArray()), 100);
        Assert.DoesNotContain("hunter2", part.Text);
        Assert.Equal(1, part.Redactions);
    }

    [Fact]
    public void FolderListsNamesAndUrlsWithoutBodies()
    {
        var child = HttpRequestDefinition.Create("List") with { Url = "{{host}}/a", Body = RequestBody.Raw(RawContentType.Text, "SECRETBODY") };
        var folder = FolderDefinition.Create("Users") with { Description = "All users" };
        var part = Make().ForFolder(folder, [child]);
        Assert.Contains("GET {{host}}/a List", part.Text);
        Assert.Contains("All users", part.Text);
        Assert.DoesNotContain("SECRETBODY", part.Text);
    }

    [Fact]
    public void VariablesAreSortedDistinctNamesOnly()
    {
        var part = Make().ForVariables(["b", "a", "b"]);
        Assert.Equal("a\nb", part.Text.ReplaceLineEndings("\n"));
        Assert.Equal(AiContextKind.Variables, part.Kind);
    }

    [Fact]
    public void TestsFailureAndUserTextAreRedacted()
    {
        var b = Make();
        var tests = b.ForTests([new("ok", true, null, TimeSpan.Zero, "t"), new("bad", false, "got hunter2", TimeSpan.Zero, "t")]);
        Assert.Equal("PASS ok\nFAIL bad: got <redacted>".Replace("<redacted>", SecretMask.Value), tests.Text.ReplaceLineEndings("\n"));
        Assert.Equal(1, tests.Redactions);

        var failure = b.ForFailure(new SendFailure(SendFailureKind.Timeout, "hunter2 timed out"));
        Assert.Equal(1, failure.Redactions);
        Assert.Equal(1, b.ForUserText("my hunter2").Redactions);
        Assert.DoesNotContain("hunter2", b.ForUserText("my hunter2").Text);
    }

    [Fact]
    public void ScriptIsRenderedWithItsPhase()
    {
        var part = Make().ForScript(new ScriptBlock(ScriptLanguage.Lua, "print(1)"), ScriptPhase.PostResponse);
        Assert.Equal("Post-response script (Lua):\nprint(1)", part.Text.ReplaceLineEndings("\n"));
    }
}
