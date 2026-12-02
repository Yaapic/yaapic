using System.Text.Json;
using Yaapic.Localization;

namespace Yaapic.Core.GraphQl;

/// <summary>Reads a <see cref="GraphQlSchema"/> from the JSON answer to <see cref="GraphQlIntrospection.Query"/>.</summary>
public static class GraphQlSchemaReader
{
    /// <summary>Reads an introspection answer.</summary>
    /// <param name="json">The answer body, <c>{"data":{"__schema":...}}</c>.</param>
    /// <returns>The schema, or an error text.</returns>
    public static GraphQlSchemaReadResult Read(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return Invalid();
            }

            if (root.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Object
                && data.TryGetProperty("__schema", out var schema) && schema.ValueKind == JsonValueKind.Object)
            {
                return new(ReadSchema(schema), null);
            }

            if (root.TryGetProperty("errors", out var errors) && errors.ValueKind == JsonValueKind.Array
                && errors.GetArrayLength() > 0 && Str(errors[0], "message") is { } message)
            {
                return new(null, message);
            }

            return Invalid();
        }
        catch (JsonException)
        {
            return Invalid();
        }
    }

    static GraphQlSchemaReadResult Invalid() => new(null, Strings.GraphQlSchemaInvalid);

    static GraphQlSchema ReadSchema(JsonElement s)
    {
        var types = Items(s, "types").Select(ReadType).Where(t => !t.Name.StartsWith("__", StringComparison.Ordinal))
            .OrderBy(t => t.Name, StringComparer.Ordinal).ToList();
        return new(RootName(s, "queryType"), RootName(s, "mutationType"), RootName(s, "subscriptionType"), types);
    }

    static string? RootName(JsonElement s, string key) =>
        s.TryGetProperty(key, out var e) && e.ValueKind == JsonValueKind.Object ? Str(e, "name") : null;

    static GraphQlType ReadType(JsonElement t) => new(
        Str(t, "kind") ?? "",
        Str(t, "name") ?? "",
        Str(t, "description"),
        Items(t, "fields").Select(ReadField).ToList(),
        Items(t, "inputFields").Select(ReadInput).ToList(),
        Items(t, "enumValues").Select(e => new GraphQlEnumValue(Str(e, "name") ?? "", Str(e, "description"), Bool(e, "isDeprecated"))).ToList(),
        Items(t, "interfaces").Select(r => Str(r, "name") ?? "").ToList(),
        Items(t, "possibleTypes").Select(r => Str(r, "name") ?? "").ToList());

    static GraphQlField ReadField(JsonElement f) => new(
        Str(f, "name") ?? "",
        Str(f, "description"),
        Items(f, "args").Select(ReadInput).ToList(),
        ReadRef(f, "type"),
        Bool(f, "isDeprecated"),
        Str(f, "deprecationReason"));

    static GraphQlInputValue ReadInput(JsonElement i) =>
        new(Str(i, "name") ?? "", Str(i, "description"), ReadRef(i, "type"), Str(i, "defaultValue"));

    static GraphQlTypeRef ReadRef(JsonElement parent, string key) =>
        parent.TryGetProperty(key, out var e) && e.ValueKind == JsonValueKind.Object ? ToRef(e) : new("", null, null);

    static GraphQlTypeRef ToRef(JsonElement e) => new(
        Str(e, "kind") ?? "",
        Str(e, "name"),
        e.TryGetProperty("ofType", out var o) && o.ValueKind == JsonValueKind.Object ? ToRef(o) : null);

    static IEnumerable<JsonElement> Items(JsonElement e, string key) =>
        e.TryGetProperty(key, out var a) && a.ValueKind == JsonValueKind.Array ? a.EnumerateArray() : [];

    static string? Str(JsonElement e, string key) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    static bool Bool(JsonElement e, string key) => e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.True;
}
