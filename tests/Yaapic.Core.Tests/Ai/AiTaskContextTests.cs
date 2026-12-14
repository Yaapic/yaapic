using Yaapic.Core.Ai;
using Yaapic.Core.Secrets;
using Yaapic.Domain.Collections;
using Yaapic.Domain.Http;
using Yaapic.Domain.Scripting;
using TestResult = Yaapic.Domain.Scripting.TestResult;

namespace Yaapic.Core.Tests.Ai;

public class AiTaskContextTests
{
    private sealed class Fake : ISecretRedactor
    {
        public string Redact(string text) => text;
    }

    private static AiTaskContext Make() => new(new AiContextBuilder(new AiRedactor(new Fake())));

    private static HttpRequestDefinition Req(ScriptLanguage lang = ScriptLanguage.JavaScript) =>
        HttpRequestDefinition.Create("R") with { Scripts = new ScriptSet(ScriptBlock.Empty, new ScriptBlock(lang, "x")) };

    private static HttpResponseData Resp(int size = 5000) =>
        new(200, "OK", [], new byte[size].Select(_ => (byte)'a').ToArray(), TimeSpan.Zero, "https://x");

    private static AiEditorState State(HttpRequestDefinition? r, HttpResponseData? resp = null, SendFailure? f = null, params TestResult[] t) =>
        new(r, resp, f, t, ["v"]);

    private static AiContextKind[] Kinds(AiTaskPlan p) => [.. p.Parts.Select(x => x.Kind)];

    [Fact]
    public void ExplainOrdersRequestResponseTests()
    {
        var plan = Make().ExplainResponse(State(Req(), Resp(), null, new TestResult("t", true, null, TimeSpan.Zero, "o")), 100);
        Assert.Equal([AiContextKind.Request, AiContextKind.Response, AiContextKind.Tests], Kinds(plan));
        Assert.Equal(AiTask.ExplainResponse, plan.Task);
    }

    [Fact]
    public void ExplainUsesFailureAndRequiresOne()
    {
        var plan = Make().ExplainResponse(State(Req(), null, new SendFailure(SendFailureKind.Timeout, "m")), 100);
        Assert.Equal([AiContextKind.Request, AiContextKind.Failure], Kinds(plan));
        Assert.Throws<InvalidOperationException>(() => Make().ExplainResponse(State(Req()), 100));
        Assert.Throws<InvalidOperationException>(() => Make().ExplainResponse(State(null, Resp()), 100));
    }

    [Fact]
    public void GenerateTestsParts()
    {
        var plan = Make().GenerateTests(State(Req(ScriptLanguage.Lua), Resp()), 100);
        Assert.Equal([AiContextKind.Request, AiContextKind.Response, AiContextKind.Script, AiContextKind.Variables], Kinds(plan));
        Assert.Equal(ScriptLanguage.Lua, plan.Language);
        Assert.Equal(ScriptPhase.PostResponse, plan.Phase);
        Assert.Equal([AiContextKind.Request, AiContextKind.Script, AiContextKind.Variables], Kinds(Make().GenerateTests(State(Req()), 100)));
        Assert.Throws<InvalidOperationException>(() => Make().GenerateTests(State(null), 100));
    }

    [Fact]
    public void DocumentationRecipes()
    {
        var folder = Make().DocumentFolder(FolderDefinition.Create("F"), []);
        Assert.Equal([AiContextKind.Folder], Kinds(folder));
        Assert.Equal(AiTask.WriteDocumentation, folder.Task);

        var plan = Make().DocumentRequest(State(Req(), Resp(5000)));
        Assert.Equal([AiContextKind.Request, AiContextKind.Response], Kinds(plan));
        Assert.Contains("[truncated, 5000 bytes total]", plan.Parts[1].Text);
        Assert.DoesNotContain(new string('a', 2049), plan.Parts[1].Text);
        Assert.Throws<InvalidOperationException>(() => Make().DocumentRequest(State(null)));
    }

    [Fact]
    public void ChatAttachesRequestOnlyWhenAskedAndOpen()
    {
        Assert.Equal([AiContextKind.Request], Kinds(Make().Chat(State(Req(), Resp()), true)));
        Assert.Empty(Make().Chat(State(Req()), false).Parts);
        Assert.Empty(Make().Chat(State(null), true).Parts);
    }
}
