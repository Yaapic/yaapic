using Yaapic.Core.Flows;
using Yaapic.Core.Runner;
using Yaapic.Domain.Flows;
using Yaapic.Domain.Http;
using Yaapic.Domain.Scripting;
using TestResult = Yaapic.Domain.Scripting.TestResult;

namespace Yaapic.Core.Tests.Flows;

public class FlowRunResultTests
{
    private static TestResult T(bool passed) => new("t", passed, null, TimeSpan.Zero, "x");

    private static FlowStepResult Step(FlowNodeKind kind, FlowStepOutcome outcome, int? status = null, params TestResult[] tests)
    {
        RunRequestResult? req = kind == FlowNodeKind.Request
            ? new RunRequestResult(Guid.NewGuid(), "r", "", HttpMethodKind.Get, "u", RunRequestOutcome.Passed, status, TimeSpan.Zero, 0, [], [], null)
            : null;
        return new FlowStepResult(0, Guid.NewGuid(), "n", kind, outcome, null, TimeSpan.Zero, req, tests, [], null);
    }

    private static FlowRunResult Run(RunStatus status, params FlowStepResult[] steps) =>
        new(Guid.NewGuid(), "f", DateTimeOffset.UnixEpoch, TimeSpan.FromSeconds(2), status, null, steps, []);

    [Fact]
    public void Summary_counts_a_mixed_result()
    {
        var s = FlowRunSummary.From(Run(
            RunStatus.Completed,
            Step(FlowNodeKind.Request, FlowStepOutcome.Passed, 200),
            Step(FlowNodeKind.Request, FlowStepOutcome.Error),
            Step(FlowNodeKind.Assert, FlowStepOutcome.Failed, null, T(false)),
            Step(FlowNodeKind.Request, FlowStepOutcome.Skipped),
            Step(FlowNodeKind.Script, FlowStepOutcome.Failed, null, T(true), T(false))));
        Assert.Equal(5, s.Steps);
        Assert.Equal(1, s.RequestsSent);
        Assert.Equal(2, s.StepsFailed);
        Assert.Equal(1, s.StepsInError);
        Assert.Equal(1, s.TestsPassed);
        Assert.Equal(2, s.TestsFailed);
        Assert.Equal(TimeSpan.FromSeconds(2), s.Duration);
        Assert.True(s.HasFailures);
    }

    [Fact]
    public void HasFailures_false_when_all_passed()
    {
        var s = FlowRunSummary.From(Run(RunStatus.Completed, Step(FlowNodeKind.Script, FlowStepOutcome.Passed, null, T(true))));
        Assert.False(s.HasFailures);
    }

    [Fact]
    public void HasFailures_true_for_a_failed_run_without_failed_step()
    {
        var s = FlowRunSummary.From(Run(RunStatus.Failed));
        Assert.True(s.RunFailed);
        Assert.True(s.HasFailures);
    }

    [Theory]
    [InlineData(RunRequestOutcome.Passed, FlowStepOutcome.Passed)]
    [InlineData(RunRequestOutcome.Failed, FlowStepOutcome.Failed)]
    [InlineData(RunRequestOutcome.Error, FlowStepOutcome.Error)]
    [InlineData(RunRequestOutcome.Skipped, FlowStepOutcome.Skipped)]
    public void Outcome_mapping(RunRequestOutcome from, FlowStepOutcome expected) =>
        Assert.Equal(expected, FlowStepOutcomes.From(from));

    [Fact]
    public void FromTests_fails_on_any_failed_test()
    {
        Assert.Equal(FlowStepOutcome.Passed, FlowStepOutcomes.FromTests([]));
        Assert.Equal(FlowStepOutcome.Passed, FlowStepOutcomes.FromTests([T(true)]));
        Assert.Equal(FlowStepOutcome.Failed, FlowStepOutcomes.FromTests([T(true), T(false)]));
    }
}
