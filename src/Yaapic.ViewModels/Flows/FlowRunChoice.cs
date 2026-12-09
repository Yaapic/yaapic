using System.Globalization;
using Yaapic.Core.Flows;
using Yaapic.Core.Runner;
using Yaapic.Localization;

namespace Yaapic.ViewModels.Flows;

/// <summary>One kept run of a flow, as an entry of the run picker of the results header (ADR 0032).</summary>
/// <param name="Result">The run result.</param>
public sealed record FlowRunChoice(FlowRunResult Result)
{
    /// <summary>Gets "time · status", for instance "14:32:05 · Passed".</summary>
    public string Label => $"{Result.StartedAt.ToLocalTime().ToString("T", CultureInfo.CurrentCulture)} · {StatusWord}";

    private string StatusWord => ListRun(Result) switch
    {
        FlowListRun.Passed => Strings.RunnerOutcomePassed,
        FlowListRun.Canceled => Strings.FlowsStatusCanceled,
        _ => Strings.RunnerOutcomeFailed,
    };

    /// <summary>Gets how a run ended, as the flow list shows it.</summary>
    /// <param name="result">The run result.</param>
    /// <returns>Passed when it completed with no failed or error step, canceled when stopped, else failed.</returns>
    internal static FlowListRun ListRun(FlowRunResult result) => result.Status switch
    {
        RunStatus.Completed when !result.Steps.Any(s => s.Outcome is FlowStepOutcome.Failed or FlowStepOutcome.Error) => FlowListRun.Passed,
        RunStatus.Canceled => FlowListRun.Canceled,
        _ => FlowListRun.Failed,
    };

    /// <summary>Gets <see cref="Label"/>, which list items expose as their accessible name.</summary>
    /// <returns>The label.</returns>
    public override string ToString() => Label;
}
