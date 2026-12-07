using Yaapic.Core.Runner;
using Yaapic.Domain.Collections;

namespace Yaapic.Core.Flows;

/// <summary>Finds the saved request a flow <c>request</c> node points to.</summary>
public interface IFlowRequestResolver
{
    /// <summary>Finds a request by id.</summary>
    /// <param name="requestId">The request id.</param>
    /// <returns>The request with its folder path, or <see langword="null"/> when it no longer exists.</returns>
    RunItem? Find(Guid requestId);

    /// <summary>Gets every request with its folder path.</summary>
    IReadOnlyList<RunItem> All { get; }
}

/// <summary>Resolves flow requests from a collection tree, indexed once.</summary>
public sealed class TreeFlowRequestResolver : IFlowRequestResolver
{
    private readonly Dictionary<Guid, RunItem> _items = [];

    /// <summary>Indexes every request of the tree.</summary>
    /// <param name="roots">The root nodes: collections (paths start with their name) and unfiled requests (empty path).</param>
    /// <exception cref="ArgumentNullException"><paramref name="roots"/> is null.</exception>
    public TreeFlowRequestResolver(IReadOnlyList<CollectionNode> roots)
    {
        ArgumentNullException.ThrowIfNull(roots);
        foreach (CollectionNode root in roots)
        {
            IEnumerable<RunItem> items = root.Kind == CollectionNodeKind.Folder
                ? RunPlanBuilder.ListRequests(root)
                : [new RunItem(root.Request!, "")];
            foreach (RunItem item in items)
            {
                _items.TryAdd(item.Request.Id, item);
            }
        }
    }

    /// <inheritdoc />
    public RunItem? Find(Guid requestId) => _items.GetValueOrDefault(requestId);

    /// <inheritdoc />
    public IReadOnlyList<RunItem> All => [.. _items.Values];
}
