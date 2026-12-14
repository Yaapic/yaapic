using Yaapic.Core.Plugins.Packages;
using Yaapic.Core.Plugins.State;
using Yaapic.Core.Plugins.Storage;

namespace Yaapic.TestDoubles;

/// <summary>An <see cref="IPluginFolderStore"/> kept in memory.</summary>
public sealed class InMemoryPluginFolderStore : IPluginFolderStore
{
    /// <summary>Gets the folders.</summary>
    public List<PluginFolder> Folders { get; } = [];

    /// <summary>Gets or sets a value indicating whether a workspace exists.</summary>
    public bool HasWorkspace { get; set; } = true;

    /// <inheritdoc/>
    public Task<IReadOnlyList<PluginFolder>> ListAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<PluginFolder>>(
            [.. Folders.OrderBy(f => f.Location).ThenBy(f => f.Name, StringComparer.Ordinal)]);

    /// <inheritdoc/>
    public Task InstallAsync(PluginLocation location, string pluginId, PluginPackage package, CancellationToken ct)
    {
        Folders.RemoveAll(f => f.Location == location && f.Name == pluginId);
        Folders.Add(new PluginFolder(location, pluginId, PathOf(location, pluginId), package, []));
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task RemoveAsync(PluginLocation location, string pluginId, CancellationToken ct)
    {
        Folders.RemoveAll(f => f.Location == location && f.Name == pluginId);
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public string PathOf(PluginLocation location, string pluginId) => $"/{location}/plugins/{pluginId}";
}
