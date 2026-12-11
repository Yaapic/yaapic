using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Yaapic.Core.Auth;
using Yaapic.Core.Http;
using Yaapic.Core.Plugins.Catalog;
using Yaapic.Core.Plugins.Runtime;
using Yaapic.Domain.Http;
using Yaapic.Localization;

namespace Yaapic.Core.Plugins.Adapters;

/// <summary>Signs a request through an authentication method contributed by a plugin (ADR 0033, "Authentication plugins in requests").</summary>
/// <param name="contributions">The enabled plugin contributions.</param>
/// <param name="calls">Runs the plugin function.</param>
public sealed class PluginAuthMethod(IPluginContributions contributions, PluginCallRunner calls) : IAuthMethod
{
    private const int MaxBodyBytes = 1024 * 1024;

    /// <inheritdoc/>
    public AuthKind Kind => AuthKind.Plugin;

    /// <inheritdoc/>
    public async Task<AuthenticationResult> ApplyAsync(ResolvedRequest request, ResolvedAuth auth, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(auth);
        var settings = auth.Plugin;
        PluginEntry? plugin = null;
        var contribution = settings is null ? null : contributions.FindAuthMethod(settings.PluginId, settings.MethodId, out plugin);
        if (settings is null || contribution is null || plugin is null)
        {
            return AuthenticationResult.Fail(Strings.PluginAuthNotInstalled(settings?.PluginId ?? ""));
        }

        var result = await calls.RunAsync(plugin, PluginCallKind.Auth, contribution.Function, ToJson(request, contribution, settings), ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        if (!result.IsSuccess || result.ResultJson is not { } json)
        {
            return Failed(plugin.Id, result.Error ?? result.Status.ToString());
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return Failed(plugin.Id, Strings.PluginRunMustReturnObject);
            }

            if (root.TryGetProperty("error", out var error) && error.ValueKind != JsonValueKind.Null)
            {
                return Failed(plugin.Id, error.ValueKind == JsonValueKind.String ? error.GetString() ?? "" : error.GetRawText());
            }

            var headers = ReadPairs(root, "headers");
            var query = ReadPairs(root, "query");
            foreach (var (name, value) in headers)
            {
                if (!IsToken(name))
                {
                    return AuthenticationResult.Fail(Strings.PluginAuthInvalidHeader(name));
                }

                if (value.AsSpan().ContainsAny('\r', '\n'))
                {
                    return AuthenticationResult.Fail(Strings.PluginAuthInvalidHeader(name));
                }
            }

            var kept = request.Headers.Where(h => !headers.Any(n => n.Name.Equals(h.Key, StringComparison.OrdinalIgnoreCase)));
            var signed = request with { Headers = [.. kept, .. headers.Select(h => new KeyValueEntry(h.Name, h.Value))] };
            foreach (var (name, value) in query)
            {
                signed = signed.WithQueryParameter(name, value);
            }

            return AuthenticationResult.Success(signed);
        }
        catch (JsonException)
        {
            return Failed(plugin.Id, Strings.PluginRunMustReturnObject);
        }
    }

    private static AuthenticationResult Failed(string pluginId, string error) =>
        AuthenticationResult.Fail(Strings.PluginAuthFailed(pluginId, error.ReplaceLineEndings(" ")));

    private static List<(string Name, string Value)> ReadPairs(JsonElement root, string property)
    {
        var list = new List<(string, string)>();
        if (root.TryGetProperty(property, out var array) && array.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in array.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.Object
                    && item.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String
                    && item.TryGetProperty("value", out var v) && v.ValueKind == JsonValueKind.String)
                {
                    list.Add((n.GetString()!, v.GetString()!));
                }
            }
        }

        return list;
    }

    private static bool IsToken(string name) =>
        name.Length > 0 && name.All(c => c < 128 && (char.IsAsciiLetterOrDigit(c) || "!#$%&'*+-.^_`|~".Contains(c, StringComparison.Ordinal)));

    private static string ToJson(ResolvedRequest request, Manifest.AuthMethodContribution method, ResolvedPluginAuth settings)
    {
        using var stream = new MemoryStream();
        using (var w = new Utf8JsonWriter(stream, new JsonWriterOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
        {
            w.WriteStartObject();
            w.WriteStartObject("request");
            w.WriteString("method", request.Method.ToText());
            w.WriteString("url", request.Url);
            w.WriteStartArray("headers");
            foreach (var h in request.Headers)
            {
                w.WriteStartObject();
                w.WriteString("name", h.Key);
                w.WriteString("value", h.Value);
                w.WriteEndObject();
            }

            w.WriteEndArray();
            var text = request.Parts is null && request.BodyFilePath is null ? request.BodyText : null;
            var truncated = text is not null && Encoding.UTF8.GetByteCount(text) > MaxBodyBytes;
            w.WriteString("body", truncated ? null : text);
            w.WriteBoolean("bodyTruncated", truncated);
            w.WriteEndObject();
            w.WriteStartObject("fields");
            var written = new HashSet<string>(StringComparer.Ordinal);
            foreach (var field in method.Fields)
            {
                var saved = settings.Fields.FirstOrDefault(f => f.Key == field.Name);
                w.WriteString(field.Name, saved?.Value ?? field.Default);
                written.Add(field.Name);
            }

            foreach (var extra in settings.Fields.Where(f => written.Add(f.Key)))
            {
                w.WriteString(extra.Key, extra.Value);
            }

            w.WriteEndObject();
            w.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }
}
