using Yaapic.Domain.Http;

namespace Yaapic.Core.Plugins.Runtime;

/// <summary>The response handed back to a plugin.</summary>
/// <param name="Status">The HTTP status code.</param>
/// <param name="Headers">The response headers.</param>
/// <param name="Body">The body text, cut at <see cref="PluginLimits.MaxHttpBodyBytes"/>.</param>
/// <param name="Truncated">Whether the body was cut.</param>
public sealed record PluginHttpResponse(int Status, IReadOnlyList<KeyValueEntry> Headers, string Body, bool Truncated);
