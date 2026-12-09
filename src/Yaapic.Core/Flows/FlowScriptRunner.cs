using Yaapic.Core.Http;
using Yaapic.Core.Runner;
using Yaapic.Core.Scripting;
using Yaapic.Core.Secrets;
using Yaapic.Core.Variables;
using Yaapic.Domain.Flows;
using Yaapic.Domain.Http;
using Yaapic.Domain.Scripting;
using Yaapic.Localization;

namespace Yaapic.Core.Flows;

/// <summary>The outcome of running the script of a flow <c>script</c> node.</summary>
/// <param name="Run">The script run, redacted.</param>
/// <param name="Locals">The local variables the script left, in first-write order.</param>
/// <param name="Console">The console lines: the script's, the <c>yaapic.sendRequest</c> network lines, then the warnings; redacted.</param>
/// <param name="Tests">The test results of the script, redacted.</param>
/// <param name="Error">The error text, or <see langword="null"/> when the run succeeded.</param>
public sealed record FlowScriptOutcome(
    ScriptRunResult Run,
    IReadOnlyList<KeyValueEntry> Locals,
    IReadOnlyList<ConsoleEntry> Console,
    IReadOnlyList<TestResult> Tests,
    string? Error);

/// <summary>Runs the script of a flow <c>script</c> node once, as a post-response script over the node's input payload (ADR 0032).</summary>
/// <param name="sender">The plain sender used by <c>yaapic.sendRequest</c>.</param>
/// <param name="engines">The script engines.</param>
/// <param name="time">The clock; stamps the console lines.</param>
/// <param name="scopes">The variable scope source and persistence port.</param>
/// <param name="redactor">Scrubs secret values from the outcome; <see langword="null"/> keeps it as is.</param>
public sealed class FlowScriptRunner(
    RequestSender sender,
    ScriptEngineRegistry engines,
    TimeProvider time,
    IRunScopeSource scopes,
    ISecretRedactor? redactor = null)
{
    // Masks the vault values in a text the app keeps after a run, as it does for the script outcome.
    internal string Redact(string text) => redactor?.Redact(text) ?? text;

    /// <summary>Runs the node's script.</summary>
    /// <param name="node">The <c>script</c> node.</param>
    /// <param name="input">The payload the node received.</param>
    /// <param name="state">The in-memory variable state of the run; receives the changes of the script.</param>
    /// <param name="flowVariables">The current flow variables, exposed as the iteration data layer.</param>
    /// <param name="persist">Whether variable changes are saved through the scope source.</param>
    /// <param name="limits">The script limits, or <see langword="null"/> for the defaults.</param>
    /// <param name="ct">The cancellation token; cancelling it gives a canceled run, never an exception.</param>
    /// <returns>The outcome.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public async Task<FlowScriptOutcome> RunAsync(
        FlowNode node,
        FlowPayload input,
        RunVariableState state,
        IReadOnlyList<KeyValueEntry> flowVariables,
        bool persist,
        ScriptLimits? limits,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(flowVariables);
        limits ??= ScriptLimits.Default;
        var block = node.Script ?? ScriptBlock.Empty;
        var origin = Strings.ScriptOriginFlow(node.Name);

        Guid scopeId = input.RequestId ?? Guid.Empty;
        IReadOnlyList<VariableScopeKind> writable = scopes.GetWritableScopes(scopeId);
        var overlay = new ScriptVariableOverlay(
            Scopes(input.RequestId, state, flowVariables),
            writable.Contains(VariableScopeKind.Environment),
            writable.Contains(VariableScopeKind.Collection));
        ScriptSendService sends = new(sender, overlay, limits.MaxSendRequests, time);
        ScriptExecutionControl control = new();

        ScriptRunResult run;
        if (ct.IsCancellationRequested)
        {
            run = new(ScriptPhase.PostResponse, origin, block.Language, ScriptRunStatus.Canceled, new ScriptError(Strings.ScriptStatusCanceled), [], [], TimeSpan.Zero);
        }
        else
        {
            var host = new ScriptHost(
                overlay,
                new ScriptRequest(),
                ToResponse(input),
                new ScriptInfo("test", node.Name, node.Id, origin),
                new ScriptRunContext(0, 1, flowVariables, InRunner: false),
                control,
                sends.Send)
            {
                CancellationToken = ct,
                Phase = ScriptPhase.PostResponse,
            };
            run = await engines.Get(block.Language).RunAsync(new ScriptInvocation(block, ScriptPhase.PostResponse, origin, host, limits), ct).ConfigureAwait(false);
        }

        state.Apply(overlay.Changes);
        List<string> warnings = [.. overlay.Warnings, .. control.Warnings];
        if (persist && overlay.Changes.Count > 0)
        {
            foreach (string error in await scopes.PersistAsync(scopeId, overlay.Changes, ct).ConfigureAwait(false))
            {
                warnings.Add(Strings.RequestVariableChangesNotSaved(error));
            }
        }

        DateTimeOffset now = time.GetUtcNow();
        List<ConsoleEntry> console = [.. run.Console, .. sends.NetworkLog, .. warnings.Select(w => new ConsoleEntry(now, ConsoleLevel.Warn, ConsoleSource.System, w))];
        if (redactor is not null)
        {
            run = ScriptRedaction.Redact(redactor, run);
            console = [.. console.Select(c => ScriptRedaction.Redact(redactor, c))];
        }

        string? errorText = run.Succeeded ? null : run.Error?.Message ?? RunStepExecutor.StatusText(run.Status);
        return new FlowScriptOutcome(run, overlay.Locals, console, run.Tests, errorText);
    }

    // The scopes a node sees: the payload request's scopes (none: Guid.Empty), the run's changes, then the flow variables as data.
    internal VariableScopes Scopes(Guid? requestId, RunVariableState state, IReadOnlyList<KeyValueEntry> flowVariables) =>
        state.Overlay(scopes.GetScopes(requestId ?? Guid.Empty), new IterationDataRow(flowVariables));

    private static ScriptResponse? ToResponse(FlowPayload input)
    {
        if (input.StatusCode is not { } code)
        {
            return null;
        }

        var body = input.Body ?? "";
        return new ScriptResponse(code, "", input.Headers, body, System.Text.Encoding.UTF8.GetByteCount(body), 0, "", SetCookieParser.Parse(input.Headers));
    }
}
