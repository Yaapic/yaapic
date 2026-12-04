using Yaapic.Core.Storage;
using Yaapic.Domain.Flows;

namespace Yaapic.TestDoubles;

/// <summary>An <see cref="IFlowStore"/> kept in memory.</summary>
public sealed class InMemoryFlowStore : IFlowStore
{
    private readonly Dictionary<Guid, FlowDefinition> _items = [];

    /// <summary>Gets or sets a message that makes <see cref="SaveAsync"/> throw a <see cref="StorageException"/>; <see langword="null"/> for none.</summary>
    public string? FailureMessage { get; set; }

    /// <summary>Gets the number of <see cref="SaveAsync"/> calls.</summary>
    public int SaveCount { get; private set; }

    /// <summary>Gets or sets the warnings returned by <see cref="ListAsync"/>.</summary>
    public IReadOnlyList<string> Warnings { get; set; } = [];

    /// <inheritdoc/>
    public Task<FlowListing> ListAsync(CancellationToken ct) =>
        Task.FromResult(new FlowListing(
            [.. _items.Values.OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase).ThenBy(f => f.Id)], Warnings));

    /// <inheritdoc/>
    public Task SaveAsync(FlowDefinition flow, CancellationToken ct)
    {
        if (FailureMessage is not null)
        {
            throw new StorageException(FailureMessage);
        }

        _items[flow.Id] = flow;
        SaveCount++;
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task DeleteAsync(Guid id, CancellationToken ct)
    {
        _items.Remove(id);
        return Task.CompletedTask;
    }
}
