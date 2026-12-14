using Yaapic.Core.Ai;
using Yaapic.Core.Diff;
using Yaapic.Domain.Http;
using Yaapic.Domain.Scripting;

namespace Yaapic.Core.Tests.Ai;

public class AiProposalDiffTests
{
    private static HttpRequestDefinition Current() => HttpRequestDefinition.Create("Users") with
    {
        Url = "https://a.test/users",
        Scripts = new ScriptSet(new ScriptBlock(ScriptLanguage.JavaScript, "pre()"), new ScriptBlock(ScriptLanguage.JavaScript, "post()")),
    };

    private static RequestProposal Propose(HttpRequestDefinition r) => new(r, []);

    [Fact]
    public void OnlyChangedFieldsAreListed()
    {
        var c = Current();
        var p = Propose(c with { Id = Guid.NewGuid(), Name = "Other", Method = HttpMethodKind.Post, Body = RequestBody.Raw(RawContentType.Json, "{}") });

        var changes = AiProposalDiff.ForRequest(c, p);

        Assert.Equal(2, changes.Count);
        Assert.Equal("POST", changes[0].After);
        Assert.Contains(changes[1].Lines, l => l.Op == DiffOp.Added && l.Text == "{}");
    }

    [Fact]
    public void ApplyKeepsIdSettingsProtocolNameAndUntouchedScripts()
    {
        var c = Current() with { Settings = new RequestSettings(false, 7) };
        var proposed = Current() with
        {
            Id = Guid.NewGuid(),
            Name = "Renamed",
            Url = "https://b.test",
            Scripts = new ScriptSet(ScriptBlock.Empty, new ScriptBlock(ScriptLanguage.Lua, "new()")),
        };

        var r = AiProposalDiff.ApplyRequest(c, Propose(proposed));

        Assert.Equal(c.Id, r.Id);
        Assert.Equal("Users", r.Name);
        Assert.Equal(c.Settings, r.Settings);
        Assert.Equal(c.Protocol, r.Protocol);
        Assert.Equal("https://b.test", r.Url);
        Assert.Equal("pre()", r.Scripts.PreRequest.Source);
        Assert.Equal("new()", r.Scripts.PostResponse.Source);
    }

    [Fact]
    public void CanApplyToIsFalseForWebSocket()
    {
        Assert.True(AiProposalDiff.CanApplyTo(Current()));
        Assert.False(AiProposalDiff.CanApplyTo(HttpRequestDefinition.Create("ws", RequestProtocol.WebSocket)));
    }

    [Theory]
    [InlineData("", "x()", "x()")]
    [InlineData("a();\n\n", "x()", "a();\n\nx()")]
    public void AppendScriptJoinsWithABlankLine(string current, string code, string expected) =>
        Assert.Equal(expected, AiProposalDiff.AppendScript(current, code));

    [Fact]
    public void UnknownVariablesIgnoreDynamicOnes() =>
        Assert.Equal(["token"], AiProposalDiff.UnknownVariables("{{host}} {{$guid}} {{token}} {{token}}", ["host"]));

    [Fact]
    public void OversizeDiffGivesNoLines()
    {
        var big = string.Join('\n', Enumerable.Repeat("x", LineDiff.MaxTotalLines));

        Assert.Empty(AiProposalDiff.ForText(big, big + "\ny"));
        Assert.NotEmpty(AiProposalDiff.ForText("a", "b"));
    }
}
