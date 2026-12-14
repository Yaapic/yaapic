using Yaapic.Core.Ai;
using Yaapic.Domain.Scripting;

namespace Yaapic.Core.Tests.Ai;

public class AiPromptsAndPreviewTests
{
    private static readonly AiContextPart A = new(AiContextKind.Request, "Request", "GET /a", 2);
    private static readonly AiContextPart B = new(AiContextKind.Response, "Response", "200 OK", 1);

    private static AiOutboundPreview Preview() => new(
        AiProviderKind.Anthropic, "api.anthropic.com", "m", "sys", [new(AiRole.User, "old")], "question", [A, B], new HashSet<int>());

    [Theory]
    [InlineData(AiTask.Chat, ScriptLanguage.JavaScript, "answer the user's question")]
    [InlineData(AiTask.GenerateRequest, ScriptLanguage.JavaScript, "one yaapic-request block")]
    [InlineData(AiTask.ExplainResponse, ScriptLanguage.JavaScript, "explain the response")]
    [InlineData(AiTask.GenerateTests, ScriptLanguage.JavaScript, "post-response JavaScript script")]
    [InlineData(AiTask.GenerateTests, ScriptLanguage.Lua, "post-response Lua script")]
    [InlineData(AiTask.WriteDocumentation, ScriptLanguage.Lua, "concise Markdown")]
    public void System_prompt_holds_role_contract_rules_and_task(AiTask task, ScriptLanguage lang, string taskFragment)
    {
        var prompt = AiPromptBuilder.System(task, lang, "French");
        Assert.StartsWith("You help users of Yaapic, an API client.", prompt, StringComparison.Ordinal);
        Assert.Contains("info string yaapic-request", prompt, StringComparison.Ordinal);
        Assert.Contains($"info string {(lang == ScriptLanguage.Lua ? "lua" : "javascript")} ", prompt, StringComparison.Ordinal);
        Assert.Contains("At most one proposal block", prompt, StringComparison.Ordinal);
        Assert.Contains("Keep every {{variable}} reference", prompt, StringComparison.Ordinal);
        Assert.Contains("Write explanations in French.", prompt, StringComparison.Ordinal);
        Assert.Contains(taskFragment, prompt, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("{0}", prompt, StringComparison.Ordinal);
        Assert.DoesNotContain("{1}", prompt, StringComparison.Ordinal);
    }

    [Fact]
    public void Task_text_is_the_user_text_for_chat_and_a_fixed_sentence_for_quick_actions()
    {
        Assert.Equal("hello", AiPromptBuilder.TaskText(AiTask.Chat, "hello"));
        Assert.Equal("Explain this response.", AiPromptBuilder.TaskText(AiTask.ExplainResponse, null));
        Assert.Equal("Create a request from this description.\n\nlist users", AiPromptBuilder.TaskText(AiTask.GenerateRequest, "list users"));
    }

    [Fact]
    public void Composed_message_has_included_parts_in_order_then_the_user_text()
    {
        Assert.Equal("### Request\nGET /a\n\n### Response\n200 OK\n\nquestion", Preview().ComposeUserMessage());
        Assert.Equal("### Response\n200 OK\n\nquestion", Preview().WithExcluded(0, true).ComposeUserMessage());
    }

    [Fact]
    public void Statistics_follow_the_exclusions()
    {
        var all = Preview();
        var chars = "sys".Length + "old".Length + all.ComposeUserMessage().Length;
        Assert.Equal(chars, all.Characters);
        Assert.Equal((chars + 3) / 4, all.EstimatedTokens);
        Assert.Equal(3, all.Redactions);

        var less = all.WithExcluded(0, true);
        Assert.Equal(1, less.Redactions);
        Assert.True(less.Characters < all.Characters);
        Assert.Equal(3, less.WithExcluded(0, false).Redactions);
    }

    [Fact]
    public void ToRequest_carries_the_history_then_the_composed_message()
    {
        var request = Preview().ToRequest(500);
        Assert.Equal(("m", "sys", 500), (request.Model, request.System, request.MaxOutputTokens));
        Assert.Equal(2, request.Messages.Count);
        Assert.Equal("old", request.Messages[0].Text);
        Assert.Equal(AiRole.User, request.Messages[1].Role);
        Assert.Equal(Preview().ComposeUserMessage(), request.Messages[1].Text);
    }
}
