using System.Text.Json;
using Yaapic.Localization;

namespace Yaapic.Core.Http;

/// <summary>The outcome of <see cref="GraphQlBody.Build"/>.</summary>
/// <param name="Json">The JSON envelope, or null when the variables are invalid.</param>
/// <param name="Error">The error message, or null when the envelope was built.</param>
public sealed record GraphQlBuildResult(string? Json, string? Error);

/// <summary>Builds the standard GraphQL-over-HTTP JSON envelope.</summary>
public static class GraphQlBody
{
    /// <summary>Builds <c>{"query":...,"variables":...,"operationName":...}</c> as compact JSON.</summary>
    /// <param name="query">The query text.</param>
    /// <param name="variables">The variables as JSON text; empty to omit them.</param>
    /// <param name="operationName">The operation name; empty to omit it.</param>
    /// <returns>The envelope, or an error when the variables are not a JSON object or <c>null</c>.</returns>
    public static GraphQlBuildResult Build(string query, string variables, string operationName)
    {
        ArgumentNullException.ThrowIfNull(query);
        JsonDocument? doc = null;
        try
        {
            if (!string.IsNullOrWhiteSpace(variables))
            {
                try
                {
                    doc = JsonDocument.Parse(variables);
                }
                catch (JsonException ex)
                {
                    return new(null, Strings.GraphQlVariablesInvalid(ex.Message));
                }

                if (doc.RootElement.ValueKind is not (JsonValueKind.Object or JsonValueKind.Null))
                {
                    return new(null, Strings.GraphQlVariablesInvalid($"found {doc.RootElement.ValueKind.ToString().ToLowerInvariant()}"));
                }
            }

            using MemoryStream stream = new();
            using (Utf8JsonWriter w = new(stream))
            {
                w.WriteStartObject();
                w.WriteString("query", query);
                if (doc is not null)
                {
                    w.WritePropertyName("variables");
                    doc.RootElement.WriteTo(w);
                }

                if (!string.IsNullOrEmpty(operationName))
                {
                    w.WriteString("operationName", operationName);
                }

                w.WriteEndObject();
            }

            return new(System.Text.Encoding.UTF8.GetString(stream.ToArray()), null);
        }
        finally
        {
            doc?.Dispose();
        }
    }
}
