using System.Text;
using System.Text.Json;
using Yaapic.Domain.Mocks;

namespace Yaapic.Core.Mocks;

/// <summary>Resolves parsed JSON paths against a JSON document.</summary>
public static class MockBodyPathResolver
{
    /// <summary>Follows the segments from the root.</summary>
    /// <param name="root">The JSON root.</param>
    /// <param name="segments">The parsed path.</param>
    /// <param name="value">The node found.</param>
    /// <returns><see langword="true"/> when the path resolves.</returns>
    public static bool TryResolve(JsonElement root, IReadOnlyList<MockBodyPathSegment> segments, out JsonElement value)
    {
        value = root;
        foreach (var s in segments)
        {
            if (s.Property is not null)
            {
                if (value.ValueKind != JsonValueKind.Object || !value.TryGetProperty(s.Property, out value))
                {
                    return false;
                }
            }
            else
            {
                if (value.ValueKind != JsonValueKind.Array || s.Index >= value.GetArrayLength())
                {
                    return false;
                }

                value = value[s.Index];
            }
        }

        return true;
    }

    /// <summary>Gets the text a condition compares for a node.</summary>
    /// <param name="e">The node.</param>
    /// <returns>The unescaped string, the raw JSON of a scalar, or the compact JSON of a container.</returns>
    public static string ToConditionText(JsonElement e)
    {
        switch (e.ValueKind)
        {
            case JsonValueKind.String:
                return e.GetString() ?? "";
            case JsonValueKind.Object:
            case JsonValueKind.Array:
                using (var stream = new MemoryStream())
                {
                    using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = false }))
                    {
                        e.WriteTo(writer);
                    }

                    return Encoding.UTF8.GetString(stream.ToArray());
                }

            default:
                return e.GetRawText();
        }
    }
}
