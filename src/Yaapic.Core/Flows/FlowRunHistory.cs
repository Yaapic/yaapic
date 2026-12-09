using Yaapic.Domain.Flows;

namespace Yaapic.Core.Flows;

/// <summary>
/// The last runs of each flow, kept in memory for the session (ADR 0032 amendment "Run history"): at most
/// <see cref="FlowLimits.MaxRunsPerFlow"/> per flow, and at most <see cref="FlowLimits.MaxKeptResponseBytesPerSession"/> of kept
/// response bodies overall, the oldest runs losing their responses first. Not thread-safe.
/// </summary>
public sealed class FlowRunHistory
{
    private readonly Dictionary<Guid, List<FlowRunResult>> _runs = [];

    /// <summary>Gets the response body bytes kept over every run of the history.</summary>
    public long KeptBytes => _runs.Values.SelectMany(static l => l).Sum(KeptOf);

    /// <summary>Adds a finished run as the newest of its flow.</summary>
    /// <param name="result">The run result.</param>
    /// <exception cref="ArgumentNullException"><paramref name="result"/> is null.</exception>
    public void Add(FlowRunResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (!_runs.TryGetValue(result.FlowId, out List<FlowRunResult>? list))
        {
            _runs[result.FlowId] = list = [];
        }

        list.Insert(0, result);
        if (list.Count > FlowLimits.MaxRunsPerFlow)
        {
            list.RemoveRange(FlowLimits.MaxRunsPerFlow, list.Count - FlowLimits.MaxRunsPerFlow);
        }

        long kept = KeptBytes;
        foreach (FlowRunResult old in _runs.Values.SelectMany(static l => l).Where(r => r != result && KeptOf(r) > 0).OrderBy(static r => r.StartedAt).ToList())
        {
            if (kept <= FlowLimits.MaxKeptResponseBytesPerSession)
            {
                break;
            }

            kept -= KeptOf(old);
            List<FlowRunResult> owner = _runs[old.FlowId];
            owner[owner.IndexOf(old)] = old with { Steps = [.. old.Steps.Select(static s => s with { Response = null, IsResponseTruncated = false })] };
        }
    }

    /// <summary>Gets the runs of a flow.</summary>
    /// <param name="flowId">The flow id.</param>
    /// <returns>The runs, newest first; empty when the flow has none.</returns>
    public IReadOnlyList<FlowRunResult> Get(Guid flowId) => _runs.TryGetValue(flowId, out List<FlowRunResult>? list) ? [.. list] : [];

    /// <summary>Forgets the runs of a flow, for instance when it is deleted.</summary>
    /// <param name="flowId">The flow id.</param>
    public void Remove(Guid flowId) => _runs.Remove(flowId);

    private static long KeptOf(FlowRunResult r) => r.Steps.Sum(static s => (long)(s.Response?.Body.Length ?? 0));
}
