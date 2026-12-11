using Yaapic.Domain.Collections;
using Yaapic.Domain.Http;
using Yaapic.Domain.Scripting;

namespace Yaapic.Core.Ai;

/// <summary>What the editor currently shows, as input to the context recipes.</summary>
/// <param name="Request">The open request, if any.</param>
/// <param name="Response">The last response, if any.</param>
/// <param name="Failure">The last send failure, if any.</param>
/// <param name="Tests">The test results of the last send.</param>
/// <param name="VariableNames">The names of the variables in scope.</param>
public sealed record AiEditorState(
    HttpRequestDefinition? Request,
    HttpResponseData? Response,
    SendFailure? Failure,
    IReadOnlyList<TestResult> Tests,
    IReadOnlyList<string> VariableNames);

/// <summary>The task, its default context parts and the script target it implies.</summary>
/// <param name="Task">The task.</param>
/// <param name="Parts">The parts attached by default, in order.</param>
/// <param name="Language">The language of any proposed script.</param>
/// <param name="Phase">The phase of any proposed script.</param>
public sealed record AiTaskPlan(AiTask Task, IReadOnlyList<AiContextPart> Parts, ScriptLanguage Language, ScriptPhase Phase);

/// <summary>Decides which context parts each feature attaches by default (ADR 0035, "Features").</summary>
/// <param name="builder">The context builder.</param>
public sealed class AiTaskContext(AiContextBuilder builder)
{
    private const int DocumentationExcerptBytes = 2048;

    /// <summary>Context for "explain this response or error".</summary>
    /// <param name="state">The editor state.</param>
    /// <param name="excerptBytes">The response body excerpt size.</param>
    /// <returns>The plan.</returns>
    /// <exception cref="InvalidOperationException">There is no request, or neither a response nor a failure.</exception>
    public AiTaskPlan ExplainResponse(AiEditorState state, int excerptBytes)
    {
        var request = state.Request ?? throw new InvalidOperationException("A request is required.");
        List<AiContextPart> parts = [builder.ForRequest(request)];
        if (state.Response is { } response)
        {
            parts.Add(builder.ForResponse(response, excerptBytes));
        }
        else if (state.Failure is { } failure)
        {
            parts.Add(builder.ForFailure(failure));
        }
        else
        {
            throw new InvalidOperationException("A response or a failure is required.");
        }

        if (state.Tests.Count > 0)
        {
            parts.Add(builder.ForTests(state.Tests));
        }

        return Plan(AiTask.ExplainResponse, parts, request);
    }

    /// <summary>Context for "generate tests".</summary>
    /// <param name="state">The editor state.</param>
    /// <param name="excerptBytes">The response body excerpt size.</param>
    /// <returns>The plan, targeting the post-response script.</returns>
    /// <exception cref="InvalidOperationException">There is no request.</exception>
    public AiTaskPlan GenerateTests(AiEditorState state, int excerptBytes)
    {
        var request = state.Request ?? throw new InvalidOperationException("A request is required.");
        List<AiContextPart> parts = [builder.ForRequest(request)];
        if (state.Response is { } response)
        {
            parts.Add(builder.ForResponse(response, excerptBytes));
        }

        parts.Add(builder.ForScript(request.Scripts.PostResponse, ScriptPhase.PostResponse));
        parts.Add(builder.ForVariables(state.VariableNames));
        return Plan(AiTask.GenerateTests, parts, request);
    }

    /// <summary>Context for documenting a folder.</summary>
    /// <param name="folder">The folder.</param>
    /// <param name="children">Its requests.</param>
    /// <returns>The plan.</returns>
    public AiTaskPlan DocumentFolder(FolderDefinition folder, IReadOnlyList<HttpRequestDefinition> children) =>
        Plan(AiTask.WriteDocumentation, [builder.ForFolder(folder, children)], null);

    /// <summary>Context for documenting a request.</summary>
    /// <param name="state">The editor state.</param>
    /// <returns>The plan; the response excerpt is capped at 2048 bytes.</returns>
    /// <exception cref="InvalidOperationException">There is no request.</exception>
    public AiTaskPlan DocumentRequest(AiEditorState state)
    {
        var request = state.Request ?? throw new InvalidOperationException("A request is required.");
        List<AiContextPart> parts = [builder.ForRequest(request)];
        if (state.Response is { } response)
        {
            parts.Add(builder.ForResponse(response, DocumentationExcerptBytes));
        }

        return Plan(AiTask.WriteDocumentation, parts, request);
    }

    /// <summary>Context for free chat.</summary>
    /// <param name="state">The editor state.</param>
    /// <param name="includeRequest">Whether the user attached the open request.</param>
    /// <returns>The plan.</returns>
    public AiTaskPlan Chat(AiEditorState state, bool includeRequest) =>
        Plan(AiTask.Chat, includeRequest && state.Request is { } r ? [builder.ForRequest(r)] : [], state.Request);

    private static AiTaskPlan Plan(AiTask task, IReadOnlyList<AiContextPart> parts, HttpRequestDefinition? request) =>
        new(task, parts, request?.Scripts.PostResponse.Language ?? ScriptLanguage.JavaScript, ScriptPhase.PostResponse);
}
