using Yaapic.Core.Plugins.State;

namespace Yaapic.TestDoubles;

/// <summary>An <see cref="IPluginStateStore"/> kept in memory.</summary>
public sealed class InMemoryPluginStateStore : IPluginStateStore
{
    /// <summary>Gets or sets the stored approvals.</summary>
    public IReadOnlyList<PluginApproval> Approvals { get; set; } = [];

    /// <inheritdoc/>
    public Task<IReadOnlyList<PluginApproval>> LoadAsync(CancellationToken ct) => Task.FromResult(Approvals);

    /// <inheritdoc/>
    public Task SaveAsync(IReadOnlyList<PluginApproval> approvals, CancellationToken ct)
    {
        Approvals = approvals;
        return Task.CompletedTask;
    }
}
