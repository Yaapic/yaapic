using Yaapic.Core.Storage;

namespace Yaapic.Core.Plugins.State;

/// <summary>Persists, per user and outside every workspace, the plugin approvals.</summary>
public interface IPluginStateStore
{
    /// <summary>Loads the approvals; a missing or unreadable store means nothing is approved.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The approvals, empty when none.</returns>
    Task<IReadOnlyList<PluginApproval>> LoadAsync(CancellationToken ct);

    /// <summary>Replaces the stored approvals.</summary>
    /// <param name="approvals">The approvals to store.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task completing when saved.</returns>
    /// <exception cref="StorageException">The store cannot be written.</exception>
    Task SaveAsync(IReadOnlyList<PluginApproval> approvals, CancellationToken ct);
}
