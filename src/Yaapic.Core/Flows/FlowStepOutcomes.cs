using Yaapic.Core.Runner;
using Yaapic.Domain.Scripting;

namespace Yaapic.Core.Flows;

/// <summary>Maps results to flow step outcomes.</summary>
public static class FlowStepOutcomes
{
    /// <summary>Maps a request outcome to a step outcome.</summary>
    /// <param name="outcome">The request outcome.</param>
    /// <returns>The step outcome.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="outcome"/> is not a defined value.</exception>
    public static FlowStepOutcome From(RunRequestOutcome outcome) => outcome switch
    {
        RunRequestOutcome.Passed => FlowStepOutcome.Passed,
        RunRequestOutcome.Failed => FlowStepOutcome.Failed,
        RunRequestOutcome.Error => FlowStepOutcome.Error,
        RunRequestOutcome.Skipped => FlowStepOutcome.Skipped,
        _ => throw new ArgumentOutOfRangeException(nameof(outcome)),
    };

    /// <summary>Gets the outcome of a set of tests.</summary>
    /// <param name="tests">The test results.</param>
    /// <returns><see cref="FlowStepOutcome.Failed"/> when one failed, else <see cref="FlowStepOutcome.Passed"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="tests"/> is null.</exception>
    public static FlowStepOutcome FromTests(IReadOnlyList<TestResult> tests)
    {
        ArgumentNullException.ThrowIfNull(tests);
        return tests.Any(static t => !t.Passed) ? FlowStepOutcome.Failed : FlowStepOutcome.Passed;
    }
}
