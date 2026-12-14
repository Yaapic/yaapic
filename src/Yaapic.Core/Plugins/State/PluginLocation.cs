namespace Yaapic.Core.Plugins.State;

/// <summary>Where a plugin is installed.</summary>
public enum PluginLocation
{
    /// <summary>In the per-user plugin folder.</summary>
    User,

    /// <summary>In the plugin folder of one workspace.</summary>
    Workspace,
}
