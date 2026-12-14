namespace Yaapic.Core.Plugins.State;

/// <summary>What the user approved for one installed plugin version.</summary>
/// <param name="Key">The state key, see <see cref="PluginStateKey"/>.</param>
/// <param name="Version">The approved version.</param>
/// <param name="ContentHash">The content hash of the approved package.</param>
/// <param name="GrantedNetwork">The network host patterns the user granted.</param>
/// <param name="Enabled">Whether the plugin is enabled.</param>
/// <param name="ApprovedAt">When the user approved it.</param>
public sealed record PluginApproval(
    string Key,
    string Version,
    string ContentHash,
    IReadOnlyList<string> GrantedNetwork,
    bool Enabled,
    DateTimeOffset ApprovedAt);
