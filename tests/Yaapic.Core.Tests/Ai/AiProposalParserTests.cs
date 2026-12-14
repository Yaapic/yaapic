using Yaapic.Core.Ai;
using Yaapic.Domain.Http;
using Yaapic.Domain.Scripting;

namespace Yaapic.Core.Tests.Ai;

public class AiProposalParserTests
{
    private const string FullRequest = """
        {"name":"List users","method":"post","url":"{{base}}/users","unknown":1,
         "query":[{"name":"page","value":"1"}],"headers":[{"name":"Accept","value":"application/json"}],
         "body":{"kind":"json","text":"{\"a\":1}"},
         "auth":{"kind":"apikey","key":"X-Key","value":"{{key}}","location":"query"},
         "preRequestScript":"yaapic.variables.set('a','b')","postResponseScript":"yaapic.test('ok', () => {})"}
        """;

    private static IReadOnlyList<AiAnswerSegment> Parse(string answer, ScriptLanguage lang = ScriptLanguage.JavaScript) =>
        AiProposalParser.Parse(answer, lang, ScriptPhase.PostResponse);

    [Fact]
    public void Text_only_is_one_text_segment() =>
        Assert.Equal([new AiTextSegment("Hello\nworld")], Parse("Hello\nworld\n"));

    [Fact]
    public void A_request_block_maps_every_field()
    {
        var segments = Parse($"Here:\n```yaapic-request\n{FullRequest}\n```\nDone.");
        Assert.Equal(3, segments.Count);
        var r = Assert.IsType<RequestProposal>(Assert.IsType<AiProposalSegment>(segments[1]).Proposal).Request;
        Assert.Equal("List users", r.Name);
        Assert.Equal(HttpMethodKind.Post, r.Method);
        Assert.Equal("{{base}}/users", r.Url);
        Assert.Equal(new KeyValueEntry("page", "1"), Assert.Single(r.QueryParams));
        Assert.Equal(new KeyValueEntry("Accept", "application/json"), Assert.Single(r.Headers));
        Assert.Equal(RequestBody.Raw(RawContentType.Json, "{\"a\":1}"), r.Body);
        Assert.Equal((AuthKind.ApiKey, "X-Key", "{{key}}", ApiKeyLocation.Query), (r.Auth.Kind, r.Auth.Key, r.Auth.Value, r.Auth.Location));
        Assert.Equal("yaapic.variables.set('a','b')", r.Scripts.PreRequest.Source);
        Assert.Equal("yaapic.test('ok', () => {})", r.Scripts.PostResponse.Source);
        Assert.NotEqual(Guid.Empty, r.Id);
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("{\"method\":\"FETCH\",\"url\":\"/a\"}")]
    [InlineData("{\"method\":\"GET\",\"url\":\"  \"}")]
    public void Bad_request_blocks_are_invalid_segments(string json)
    {
        var segment = Assert.Single(Parse($"```yaapic-request\n{json}\n```"));
        var invalid = Assert.IsType<AiInvalidProposalSegment>(segment);
        Assert.Equal(json, invalid.Raw);
        Assert.StartsWith("This proposal could not be read:", invalid.Error, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("javascript", ScriptLanguage.JavaScript)]
    [InlineData("JS", ScriptLanguage.JavaScript)]
    [InlineData("lua", ScriptLanguage.Lua)]
    public void A_script_in_the_request_language_is_a_proposal(string info, ScriptLanguage lang)
    {
        var segment = Assert.Single(Parse($"```{info}\nprint(1)\n```", lang));
        var p = Assert.IsType<ScriptProposal>(Assert.IsType<AiProposalSegment>(segment).Proposal);
        Assert.Equal((lang, ScriptPhase.PostResponse, "print(1)"), (p.Language, p.Phase, p.Code));
        Assert.Empty(p.Warnings);
    }

    [Fact]
    public void A_postman_script_is_converted_with_its_warnings()
    {
        var segment = Assert.Single(Parse("```js\nconst v = pm.vault.get('x');\npm.environment.set('a', v);\n```"));
        var p = Assert.IsType<ScriptProposal>(Assert.IsType<AiProposalSegment>(segment).Proposal);
        Assert.Contains("yaapic.environment.set", p.Code, StringComparison.Ordinal);
        Assert.DoesNotContain("pm.", p.Code, StringComparison.Ordinal);
        Assert.NotEmpty(p.Warnings);
    }

    [Fact]
    public void A_script_in_the_other_language_is_a_code_segment_with_a_note()
    {
        var code = Assert.IsType<AiCodeSegment>(Assert.Single(Parse("```lua\nprint(1)\n```")));
        Assert.Equal("This script is in Lua; the request uses JavaScript.", code.Note);
        Assert.Equal("print(1)", code.Code);
    }

    [Fact]
    public void Markdown_is_documentation_and_other_blocks_are_code()
    {
        var segments = Parse("```md\n# Title\n```\n```json\n{}\n```");
        Assert.Equal(new DocumentationProposal("# Title"), Assert.IsType<AiProposalSegment>(segments[0]).Proposal);
        Assert.Equal(new AiCodeSegment("json", "{}"), segments[1]);
    }

    [Fact]
    public void Only_the_first_proposal_of_a_kind_counts()
    {
        var block = "```yaapic-request\n{\"method\":\"GET\",\"url\":\"/a\"}\n```\n";
        var segments = Parse(block + block);
        Assert.IsType<AiProposalSegment>(segments[0]);
        Assert.Equal("yaapic-request", Assert.IsType<AiCodeSegment>(segments[1]).Language);
    }

    [Fact]
    public void An_unterminated_fence_is_text()
    {
        var segment = Assert.Single(Parse("Intro\n```yaapic-request\n{\"method\":"));
        Assert.Equal("Intro\n```yaapic-request\n{\"method\":", Assert.IsType<AiTextSegment>(segment).Text);
    }

    [Fact]
    public void Tilde_fences_and_crlf_are_read()
    {
        var segments = Parse("A\r\n~~~lua\r\nx = 1\r\n~~~\r\nB", ScriptLanguage.Lua);
        Assert.Equal(3, segments.Count);
        Assert.Equal("x = 1", Assert.IsType<ScriptProposal>(Assert.IsType<AiProposalSegment>(segments[1]).Proposal).Code);
        Assert.Equal(new AiTextSegment("B"), segments[2]);
    }
}
