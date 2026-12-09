using Yaapic.Core.Flows;
using Yaapic.Domain.Flows;
using Yaapic.Core.Runner;
using Yaapic.Domain.Http;

namespace Yaapic.Core.Tests.Flows;

public class FlowRunHistoryTests
{
    private static readonly byte[] Body = new byte[FlowLimits.MaxKeptResponseBytes];

    // A run of `steps` request steps that each kept a full-size body (the array is shared, only its length counts).
    private static FlowRunResult Run(Guid flow, int minute, int steps = 0) => new(
        flow, "f", DateTimeOffset.UnixEpoch.AddMinutes(minute), TimeSpan.Zero, RunStatus.Completed, null,
        [.. Enumerable.Range(0, steps).Select(i => new FlowStepResult(i, Guid.NewGuid(), "n", FlowNodeKind.Request, FlowStepOutcome.Passed, null, TimeSpan.Zero, null, [], [], null)
        {
            Response = new HttpResponseData(200, "OK", [], Body, TimeSpan.Zero, "u"),
        })],
        []);

    [Fact]
    public void Keeps_the_five_newest_runs_of_a_flow_newest_first()
    {
        FlowRunHistory history = new();
        Guid flow = Guid.NewGuid();
        for (int i = 0; i < 7; i++)
        {
            history.Add(Run(flow, i));
        }

        Assert.Equal([6, 5, 4, 3, 2], history.Get(flow).Select(r => (int)r.StartedAt.Subtract(DateTimeOffset.UnixEpoch).TotalMinutes));
        Assert.Empty(history.Get(Guid.NewGuid()));
    }

    [Fact]
    public void Flows_have_their_own_history_and_remove_forgets_one()
    {
        FlowRunHistory history = new();
        Guid a = Guid.NewGuid(), b = Guid.NewGuid();
        history.Add(Run(a, 0));
        history.Add(Run(b, 1));
        history.Remove(a);

        Assert.Empty(history.Get(a));
        Assert.Single(history.Get(b));
    }

    [Fact]
    public void Past_the_session_budget_the_oldest_runs_lose_their_responses_first()
    {
        FlowRunHistory history = new();
        Guid flow = Guid.NewGuid();
        int steps = FlowLimits.MaxKeptResponseBytesPerRun / FlowLimits.MaxKeptResponseBytes;
        history.Add(Run(flow, 0, steps));
        history.Add(Run(flow, 1, steps));
        history.Add(Run(flow, 2, steps));

        Assert.True(history.KeptBytes <= FlowLimits.MaxKeptResponseBytesPerSession);
        IReadOnlyList<FlowRunResult> runs = history.Get(flow);
        Assert.Equal(3, runs.Count);
        Assert.All(runs[0].Steps, s => Assert.NotNull(s.Response));
        Assert.All(runs[2].Steps, s => Assert.Null(s.Response));
        Assert.Equal(steps, runs[2].Steps.Count);
    }
}
