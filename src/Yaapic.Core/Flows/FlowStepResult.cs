using Yaapic.Core.Runner;
using Yaapic.Domain.Flows;
using Yaapic.Domain.Scripting;

namespace Yaapic.Core.Flows;

/// <summary>The result of one node visit in a flow run.</summary>
/// <param name="Index">The position of the step in the run, in start order over the whole run.</param>
/// <param name="NodeId">The node identifier.</param>
/// <param name="NodeName">The node name.</param>
/// <param name="Kind">The node kind.</param>
/// <param name="Outcome">How the step ended.</param>
/// <param name="Port">The output port taken, or <see langword="null"/>.</param>
/// <param name="Duration">The step duration.</param>
/// <param name="Request">The request result for a request step, or <see langword="null"/>.</param>
/// <param name="Tests">The test results.</param>
/// <param name="Console">The console entries.</param>
/// <param name="Error">The error text, or <see langword="null"/>.</param>
public sealed record FlowStepResult(
    int Index,
    Guid NodeId,
    string NodeName,
    FlowNodeKind Kind,
    FlowStepOutcome Outcome,
    string? Port,
    TimeSpan Duration,
    RunRequestResult? Request,
    IReadOnlyList<TestResult> Tests,
    IReadOnlyList<ConsoleEntry> Console,
    string? Error)
{
    /// <summary>Gets the index of the enclosing <c>flow</c> step, or <see langword="null"/> at the top level.</summary>
    public int? ParentIndex { get; init; }

    /// <summary>Gets the sub-flow depth of the step (0 at the top level).</summary>
    public int Depth { get; init; }

    /// <summary>Gets the id of the flow a <c>flow</c> step called, or <see langword="null"/> for other kinds.</summary>
    public Guid? CalledFlowId { get; init; }

    /// <summary>Gets the name of the flow a <c>flow</c> step called, or <see langword="null"/> when it was not found.</summary>
    public string? CalledFlowName { get; init; }
}
