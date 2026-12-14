using Yaapic.Domain.Http;

namespace Yaapic.Core.Plugins.Runtime;

/// <summary>An HTTP request a plugin asks the host to send.</summary>
/// <param name="Method">The HTTP method.</param>
/// <param name="Url">The absolute URL.</param>
/// <param name="Headers">The request headers.</param>
/// <param name="Body">The request body, if any.</param>
public sealed record PluginHttpRequest(string Method, string Url, IReadOnlyList<KeyValueEntry> Headers, string? Body);
