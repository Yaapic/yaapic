using Yaapic.Domain.Flows;

namespace Yaapic.Core.Flows;

/// <summary>Finds the flow a <c>flow</c> node calls (ADR 0037).</summary>
public interface IFlowResolver
{
    /// <summary>Finds a flow by id.</summary>
    /// <param name="flowId">The flow id.</param>
    /// <returns>The flow, or <see langword="null"/> when it no longer exists.</returns>
    FlowDefinition? Find(Guid flowId);
}

/// <summary>Resolves called flows from a list of definitions, indexed once.</summary>
public sealed class ListFlowResolver : IFlowResolver
{
    private readonly Dictionary<Guid, FlowDefinition> _flows = [];

    /// <summary>Indexes the flows by id; the last one wins on a duplicate id.</summary>
    /// <param name="flows">The flows.</param>
    /// <exception cref="ArgumentNullException"><paramref name="flows"/> is null.</exception>
    public ListFlowResolver(IEnumerable<FlowDefinition> flows)
    {
        ArgumentNullException.ThrowIfNull(flows);
        foreach (FlowDefinition flow in flows)
        {
            _flows[flow.Id] = flow;
        }

        Flows = [.. _flows.Values];
    }

    /// <summary>Gets every indexed flow, for <see cref="FlowValidator.ValidateCalls"/>.</summary>
    public IReadOnlyList<FlowDefinition> Flows { get; }

    /// <inheritdoc />
    public FlowDefinition? Find(Guid flowId) => _flows.GetValueOrDefault(flowId);
}
