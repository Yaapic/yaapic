using Yaapic.Domain.Flows;

namespace Yaapic.Core.Storage;

/// <summary>The result of listing the saved flows.</summary>
/// <param name="Flows">The flows sorted by name (ordinal, ignoring case), then by identifier.</param>
/// <param name="Warnings">One message per unreadable file and per skipped node.</param>
public sealed record FlowListing(IReadOnlyList<FlowDefinition> Flows, IReadOnlyList<string> Warnings);

/// <summary>Persists flows.</summary>
public interface IFlowStore
{
    /// <summary>Lists every saved flow.</summary>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The flows and the warnings raised while reading them.</returns>
    /// <exception cref="StorageException">The store cannot be read.</exception>
    Task<FlowListing> ListAsync(CancellationToken ct);

    /// <summary>Inserts the flow, or replaces the one with the same identifier.</summary>
    /// <param name="flow">The flow to save.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <exception cref="StorageException">The store cannot be written.</exception>
    Task SaveAsync(FlowDefinition flow, CancellationToken ct);

    /// <summary>Deletes a flow; an unknown identifier is a no-op.</summary>
    /// <param name="id">The flow identifier.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <exception cref="StorageException">The store cannot be written.</exception>
    Task DeleteAsync(Guid id, CancellationToken ct);
}
