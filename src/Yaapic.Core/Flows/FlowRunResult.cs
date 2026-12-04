using Yaapic.Core.Runner;

namespace Yaapic.Core.Flows;

/// <summary>The result of a flow run.</summary>
/// <param name="FlowId">The flow identifier.</param>
/// <param name="FlowName">The flow name.</param>
/// <param name="StartedAt">When the run started.</param>
/// <param name="Duration">The run duration.</param>
/// <param name="Status">How the run ended.</param>
/// <param name="Error">The error text, or <see langword="null"/>.</param>
/// <param name="Steps">The steps, in execution order.</param>
/// <param name="VariableNames">The names of the final flow variables (values are never kept).</param>
public sealed record FlowRunResult(
    Guid FlowId,
    string FlowName,
    DateTimeOffset StartedAt,
    TimeSpan Duration,
    RunStatus Status,
    string? Error,
    IReadOnlyList<FlowStepResult> Steps,
    IReadOnlyList<string> VariableNames);
