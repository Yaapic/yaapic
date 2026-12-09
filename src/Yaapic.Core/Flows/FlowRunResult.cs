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
/// <param name="VariableNames">The names of the final flow variables (reports never write their values).</param>
public sealed record FlowRunResult(
    Guid FlowId,
    string FlowName,
    DateTimeOffset StartedAt,
    TimeSpan Duration,
    RunStatus Status,
    string? Error,
    IReadOnlyList<FlowStepResult> Steps,
    IReadOnlyList<string> VariableNames)
{
    /// <summary>
    /// Gets the final flow variables with their values, secret values redacted; empty unless the run kept its details
    /// (<see cref="FlowRunOptions.KeepDetails"/>). Kept in memory for the app only, never written to reports.
    /// </summary>
    public IReadOnlyList<FlowVariableValue> Variables { get; init; } = [];
}

/// <summary>A final flow variable of a run, as the app shows it.</summary>
/// <param name="Name">The variable name.</param>
/// <param name="Value">The value, with the values of the secret vault masked.</param>
/// <param name="IsSecret">Whether the variable is a secret row of the flow; views must mask its value.</param>
/// <param name="SetBy">The name of the node that set the value last, or <see langword="null"/> for the initial value.</param>
public sealed record FlowVariableValue(string Name, string Value, bool IsSecret, string? SetBy);
