using Yaapic.Core.Plugins.Packages;
using Yaapic.Core.Plugins.State;

namespace Yaapic.Core.Plugins.Storage;

/// <summary>Reads, installs and removes the plugin folders of the user and workspace locations.</summary>
public interface IPluginFolderStore
{
    /// <summary>Gets a value indicating whether a workspace plugin location exists.</summary>
    bool HasWorkspace { get; }

    /// <summary>Lists the plugin folders: user folders then workspace folders, each sorted by name.</summary>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The folders.</returns>
    Task<IReadOnlyList<PluginFolder>> ListAsync(CancellationToken ct);

    /// <summary>Installs a package atomically, replacing any existing version.</summary>
    /// <param name="location">The location.</param>
    /// <param name="pluginId">The plugin id, used as the folder name.</param>
    /// <param name="package">The files.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>A task that completes when the plugin is installed.</returns>
    Task InstallAsync(PluginLocation location, string pluginId, PluginPackage package, CancellationToken ct);

    /// <summary>Removes a plugin folder; a missing folder is not an error.</summary>
    /// <param name="location">The location.</param>
    /// <param name="pluginId">The plugin id.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>A task that completes when the folder is gone.</returns>
    Task RemoveAsync(PluginLocation location, string pluginId, CancellationToken ct);

    /// <summary>Gets the folder path of a plugin.</summary>
    /// <param name="location">The location.</param>
    /// <param name="pluginId">The plugin id.</param>
    /// <returns>The path.</returns>
    string PathOf(PluginLocation location, string pluginId);
}
