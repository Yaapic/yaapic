namespace Yaapic.Core.Plugins.State;

/// <summary>Builds the key identifying one installed plugin in the state store.</summary>
public static class PluginStateKey
{
    /// <summary>Builds the key of a plugin: <c>user/&lt;id&gt;</c> or <c>workspace/&lt;workspaceId&gt;/&lt;id&gt;</c>.</summary>
    /// <param name="location">Where the plugin is installed.</param>
    /// <param name="pluginId">The plugin id.</param>
    /// <param name="workspaceId">The workspace id, required for <see cref="PluginLocation.Workspace"/>.</param>
    /// <returns>The state key.</returns>
    /// <exception cref="ArgumentException">A workspace plugin without a workspace id.</exception>
    public static string For(PluginLocation location, string pluginId, string? workspaceId)
    {
        ArgumentException.ThrowIfNullOrEmpty(pluginId);
        if (location == PluginLocation.User)
        {
            return $"user/{pluginId}";
        }

        if (string.IsNullOrEmpty(workspaceId))
        {
            throw new ArgumentException("A workspace plugin needs a workspace id.", nameof(workspaceId));
        }

        return $"workspace/{workspaceId}/{pluginId}";
    }
}
