using Yaapic.Core.Secrets;

namespace Yaapic.Core.Ai;

/// <summary>Keeps the AI provider API keys in the workspace vault and nowhere else (ADR 0036).</summary>
/// <param name="vault">The secret vault.</param>
public sealed class AiKeyStore(ISecretVault vault)
{
    /// <summary>Gets the vault reference of the key of a provider kind.</summary>
    /// <param name="kind">The provider kind.</param>
    /// <returns>The reference, owned by <see cref="SecretOwnerKind.AiProvider"/> and named by the provider id.</returns>
    public static SecretRef For(AiProviderKind kind) => new(SecretOwnerKind.AiProvider, Guid.Empty, AiProviderIds.Id(kind));

    /// <summary>Reads a key.</summary>
    /// <param name="kind">The provider kind.</param>
    /// <param name="key">The key; empty when not found.</param>
    /// <returns><see langword="false"/> when the vault is locked or the key is missing.</returns>
    public bool TryGet(AiProviderKind kind, out string key) => vault.TryGet(For(kind), out key);

    /// <summary>Tells whether a key is stored and readable.</summary>
    /// <param name="kind">The provider kind.</param>
    /// <returns><see langword="true"/> when the vault is unlocked and holds the key.</returns>
    public bool HasKey(AiProviderKind kind) => TryGet(kind, out _);

    /// <summary>Stores a key, trimmed; an empty key removes it.</summary>
    /// <param name="kind">The provider kind.</param>
    /// <param name="key">The key.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>A task that completes when the key is stored.</returns>
    /// <exception cref="VaultException">The vault is locked or missing.</exception>
    public Task SetAsync(AiProviderKind kind, string key, CancellationToken ct)
    {
        var trimmed = key.Trim();
        return trimmed.Length == 0 ? RemoveAsync(kind, ct) : vault.SetAsync(For(kind), trimmed, ct);
    }

    /// <summary>Removes a key; a missing key is ignored.</summary>
    /// <param name="kind">The provider kind.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>A task that completes when the key is removed.</returns>
    /// <exception cref="VaultException">The vault is locked or missing.</exception>
    public Task RemoveAsync(AiProviderKind kind, CancellationToken ct) => vault.RemoveAsync(For(kind), ct);
}
