namespace Yaapic.Domain.Http;

/// <summary>The plugin authentication of a request: which plugin method signs it and with which field values.</summary>
/// <param name="PluginId">The plugin identifier.</param>
/// <param name="MethodId">The authentication method identifier inside the plugin.</param>
/// <param name="Fields">The field values, in order; names are unique.</param>
public sealed record PluginAuthSettings(string PluginId, string MethodId, IReadOnlyList<KeyValueEntry> Fields)
{
    /// <summary>Compares the fields by value, so an editor that rebuilds the list is not seen as changed.</summary>
    /// <param name="other">The settings to compare with.</param>
    /// <returns>Whether both hold the same plugin, method and fields.</returns>
    public bool Equals(PluginAuthSettings? other) =>
        other is not null && PluginId == other.PluginId && MethodId == other.MethodId && Fields.SequenceEqual(other.Fields);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(PluginId, MethodId, Fields.Count);
}
