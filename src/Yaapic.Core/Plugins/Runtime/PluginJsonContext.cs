using System.Text.Json.Serialization;

namespace Yaapic.Core.Plugins.Runtime;

/// <summary>The JSON shape of the <c>http.send</c> request as a script writes it.</summary>
/// <param name="Method">The HTTP method.</param>
/// <param name="Url">The URL.</param>
/// <param name="Headers">The header map.</param>
/// <param name="Body">The body.</param>
public sealed record PluginHttpRequestJson(string? Method, string? Url, Dictionary<string, string>? Headers, string? Body);

/// <summary>The JSON shape of the <c>http.send</c> response as a script reads it.</summary>
/// <param name="Status">The status code.</param>
/// <param name="Headers">The header map (last value wins).</param>
/// <param name="Body">The body text.</param>
/// <param name="Truncated">Whether the body was cut.</param>
public sealed record PluginHttpResponseJson(int Status, Dictionary<string, string> Headers, string Body, bool Truncated);

/// <summary>The payload of the <c>plugin.return</c> host op that Lua calls use to return a result (M9-32).</summary>
/// <param name="Json">The JSON text of the returned value.</param>
public sealed record PluginReturnJson(string Json);

/// <summary>Source-generated JSON metadata for the plugin runtime shapes (Native AOT).</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(PluginHttpRequestJson))]
[JsonSerializable(typeof(PluginHttpResponseJson))]
[JsonSerializable(typeof(PluginReturnJson))]
public sealed partial class PluginJsonContext : JsonSerializerContext;
