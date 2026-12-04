using Yaapic.Core.Runner;
using Yaapic.Domain.Flows;
using Yaapic.Domain.Scripting;

namespace Yaapic.Core.Flows;

/// <summary>The result of one node visit in a flow run.</summary>
/// <param name="Index">The position of the step in the run.</param>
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
    string? Error);
