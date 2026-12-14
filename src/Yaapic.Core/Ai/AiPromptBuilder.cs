using Yaapic.Domain.Scripting;

namespace Yaapic.Core.Ai;

/// <summary>The feature an assistant message belongs to (ADR 0035, "Features").</summary>
public enum AiTask
{
    /// <summary>Free chat.</summary>
    Chat,

    /// <summary>Generate a request from a description.</summary>
    GenerateRequest,

    /// <summary>Explain a response or an error.</summary>
    ExplainResponse,

    /// <summary>Generate tests for a request.</summary>
    GenerateTests,

    /// <summary>Write documentation for a folder or a request.</summary>
    WriteDocumentation,
}

/// <summary>Builds the constant system and task prompts sent to the model.</summary>
public static class AiPromptBuilder
{
    private const string Role = "You help users of Yaapic, an API client.";

    private const string Contract = """
        Output contract:
        - To propose a request, put exactly one JSON object in a fenced block with the info string yaapic-request: {"name", "method", "url", "query": [{"name","value"}], "headers": [{"name","value"}], "body": {"kind": "none|json|text|xml|form|urlencoded", "text", "fields": [{"name","value"}]}, "auth": {"kind": "none|basic|bearer|apikey", "username", "password", "token", "key", "value", "location": "header|query"}, "preRequestScript", "postResponseScript"}.
        - To propose a script, use a fenced block with the info string {0} and only the yaapic.* API: {1}
        - To propose documentation, use a fenced block with the info string markdown.
        - At most one proposal block per answer. Everything outside the blocks is plain text.
        """;

    private const string Rules = """
        Rules:
        - Keep every {{variable}} reference as it is.
        - Never invent secrets. Use a placeholder such as {{token}} for credentials.
        - Write explanations in {0}.
        """;

    private const string JavaScriptApi =
        "yaapic.test(name, fn), yaapic.expect(value).toBe(x), yaapic.response.status, yaapic.response.json(), yaapic.environment.get(name).";

    private const string LuaApi =
        "yaapic.test(name, fn), yaapic.expect(value):toBe(x), yaapic.response.status, yaapic.response.json(), yaapic.environment.get(name).";

    /// <summary>Builds the system prompt of a task.</summary>
    /// <param name="task">The feature.</param>
    /// <param name="scriptLanguage">The script language of the active request.</param>
    /// <param name="uiLanguageName">The name of the user interface language, used for explanations.</param>
    /// <returns>The English system prompt.</returns>
    public static string System(AiTask task, ScriptLanguage scriptLanguage, string uiLanguageName)
    {
        var lua = scriptLanguage == ScriptLanguage.Lua;
        var contract = Contract
            .Replace("{0}", lua ? "lua" : "javascript", StringComparison.Ordinal)
            .Replace("{1}", lua ? LuaApi : JavaScriptApi, StringComparison.Ordinal);
        var rules = Rules.Replace("{0}", uiLanguageName, StringComparison.Ordinal);
        return $"{Role}\n\n{contract}\n\n{rules}\n\n{TaskParagraph(task, lua ? "Lua" : "JavaScript")}";
    }

    /// <summary>Gives the user message text of a task.</summary>
    /// <param name="task">The feature.</param>
    /// <param name="userText">What the user typed, if anything.</param>
    /// <returns>The user text for chat, the fixed quick-action text otherwise (the user text is appended when given).</returns>
    public static string TaskText(AiTask task, string? userText)
    {
        var text = userText ?? string.Empty;
        var fixedText = task switch
        {
            AiTask.Chat => null,
            AiTask.GenerateRequest => "Create a request from this description.",
            AiTask.ExplainResponse => "Explain this response.",
            AiTask.GenerateTests => "Write tests for this request.",
            AiTask.WriteDocumentation => "Write documentation for this.",
            _ => null,
        };
        if (fixedText is null)
        {
            return text;
        }

        return text.Length == 0 ? fixedText : $"{fixedText}\n\n{text}";
    }

    private static string TaskParagraph(AiTask task, string language) => task switch
    {
        AiTask.Chat => "Task: answer the user's question about their API work. Propose a block only when it helps.",
        AiTask.GenerateRequest => "Task: turn the user's description, cURL command or documentation into one yaapic-request block.",
        AiTask.ExplainResponse => "Task: explain the response or the error, name the likely cause and suggest what to check. Do not propose a block.",
        AiTask.GenerateTests => $"Task: write a post-response {language} script of tests with yaapic.test and yaapic.expect, covering the status, the headers, the timing and the shape of the JSON body.",
        AiTask.WriteDocumentation => "Task: write concise Markdown documentation in one markdown block.",
        _ => string.Empty,
    };
}
