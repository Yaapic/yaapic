using System.Text.Json;
using Yaapic.Domain.Http;

namespace Yaapic.Core.Flows;

/// <summary>What an edge carries between two nodes (ADR 0032).</summary>
/// <param name="StatusCode">The response status code, when there is one.</param>
/// <param name="Headers">The response headers.</param>
/// <param name="Body">The response body text.</param>
/// <param name="RequestId">The request that produced the payload.</param>
/// <param name="Error">The transport error, when the request failed.</param>
public sealed record FlowPayload(int? StatusCode, IReadOnlyList<KeyValueEntry> Headers, string? Body, Guid? RequestId, string? Error)
{
    private readonly JsonCache _json = new();

    /// <summary>A payload with nothing in it.</summary>
    public static FlowPayload Empty { get; } = new(null, [], null, null, null);

    /// <summary>Gets the body parsed as JSON, once; <see langword="null"/> when the body is missing or not JSON.</summary>
    public JsonElement? Json => _json.Get(Body);

    /// <summary>Builds the payload one for-each iteration receives.</summary>
    /// <param name="item">The array item.</param>
    /// <param name="input">The payload the loop received.</param>
    /// <returns>A payload whose body is the item's JSON, with the status and headers cleared.</returns>
    public static FlowPayload FromItem(JsonElement item, FlowPayload input)
    {
        ArgumentNullException.ThrowIfNull(input);
        return input with { StatusCode = null, Headers = [], Body = item.GetRawText() };
    }

    // Excluded from record equality: every instance compares equal.
    private sealed class JsonCache
    {
        private readonly Lock _gate = new();
        private bool _parsed;
        private JsonElement? _value;

        public JsonElement? Get(string? body)
        {
            lock (_gate)
            {
                if (!_parsed)
                {
                    _parsed = true;
                    if (!string.IsNullOrWhiteSpace(body))
                    {
                        try
                        {
                            _value = JsonDocument.Parse(body).RootElement;
                        }
                        catch (JsonException)
                        {
                            _value = null;
                        }
                    }
                }

                return _value;
            }
        }

        public override bool Equals(object? obj) => obj is JsonCache;

        public override int GetHashCode() => 0;
    }
}
