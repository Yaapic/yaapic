using Yaapic.Core.Runner;
using Yaapic.Domain.Flows;

namespace Yaapic.Core.Flows;

/// <summary>The totals of a flow run.</summary>
/// <param name="Steps">The number of steps.</param>
/// <param name="RequestsSent">The request steps that got a response.</param>
/// <param name="StepsFailed">The steps with a failed test.</param>
/// <param name="StepsInError">The steps that ended in error.</param>
/// <param name="TestsPassed">The passed tests.</param>
/// <param name="TestsFailed">The failed tests.</param>
/// <param name="Duration">The run duration.</param>
/// <param name="RunFailed">Whether the run itself failed.</param>
public sealed record FlowRunSummary(
    int Steps,
    int RequestsSent,
    int StepsFailed,
    int StepsInError,
    int TestsPassed,
    int TestsFailed,
    TimeSpan Duration,
    bool RunFailed)
{
    /// <summary>Gets a value indicating whether a step failed, a step errored or the run failed.</summary>
    public bool HasFailures => StepsFailed > 0 || StepsInError > 0 || RunFailed;

    /// <summary>Computes the totals of a flow run.</summary>
    /// <param name="result">The run result.</param>
    /// <returns>The summary.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="result"/> is null.</exception>
    public static FlowRunSummary From(FlowRunResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        var steps = result.Steps;
        return new FlowRunSummary(
            Steps: steps.Count,
            RequestsSent: steps.Count(static s => s.Kind == FlowNodeKind.Request && s.Request?.StatusCode is not null),
            StepsFailed: steps.Count(static s => s.Outcome == FlowStepOutcome.Failed),
            StepsInError: steps.Count(static s => s.Outcome == FlowStepOutcome.Error),
            TestsPassed: steps.Sum(static s => s.Tests.Count(static t => t.Passed)),
            TestsFailed: steps.Sum(static s => s.Tests.Count(static t => !t.Passed)),
            Duration: result.Duration,
            RunFailed: result.Status == RunStatus.Failed);
    }
}
