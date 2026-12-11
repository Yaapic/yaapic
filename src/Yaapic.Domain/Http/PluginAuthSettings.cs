namespace Yaapic.Domain.Http;

/// <summary>The plugin authentication of a request: which plugin method signs it and with which field values.</summary>
/// <param name="PluginId">The plugin identifier.</param>
/// <param name="MethodId">The authentication method identifier inside the plugin.</param>
/// <param name="Fields">The field values, in order; names are unique.</param>
public sealed record PluginAuthSettings(string PluginId, string MethodId, IReadOnlyList<KeyValueEntry> Fields);
