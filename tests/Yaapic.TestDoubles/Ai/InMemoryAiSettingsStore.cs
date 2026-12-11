using Yaapic.Core.Ai;

namespace Yaapic.TestDoubles.Ai;

/// <summary>An <see cref="IAiSettingsStore"/> kept in memory.</summary>
public sealed class InMemoryAiSettingsStore : IAiSettingsStore
{
    /// <summary>Gets or sets the stored settings.</summary>
    public AiSettings Settings { get; set; } = AiSettings.Default;

    /// <inheritdoc/>
    public Task<AiSettings> LoadAsync(CancellationToken ct) => Task.FromResult(Settings);

    /// <inheritdoc/>
    public Task SaveAsync(AiSettings settings, CancellationToken ct)
    {
        Settings = settings;
        return Task.CompletedTask;
    }
}
