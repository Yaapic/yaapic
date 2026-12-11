using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Yaapic.Core.Export;
using Yaapic.Core.Http;
using Yaapic.Core.Import;
using Yaapic.Domain.Collections;
using Yaapic.Domain.Environments;
using Yaapic.Domain.Http;
using Yaapic.Domain.Scripting;
using Yaapic.Localization;

namespace Yaapic.Core.Plugins.Adapters;

/// <summary>
/// The collection JSON shared by plugin importers and exporters (apiVersion 1, ADR 0033), mapped to and from Yaapic types.
/// It is read and written with <see cref="JsonDocument"/> and <see cref="Utf8JsonWriter"/> (no reflection, Native AOT).
/// </summary>
internal static class PluginCollectionJson
{
    /// <summary>Writes an export source as the collection JSON; what cannot be expressed is reported.</summary>
    /// <param name="source">The source, secret values already blank.</param>
    /// <param name="report">Receives one warning per request authentication or body that is not exported.</param>
    /// <returns>The JSON text.</returns>
    public static string Write(ExportSource source, ImportReport report)
    {
        using var stream = new MemoryStream();
        using (var w = new Utf8JsonWriter(stream, new JsonWriterOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
        {
            w.WriteStartObject();
            w.WriteString("name", source.Name);
            WriteVars(w, "variables", source.Collection?.Folder?.Variables ?? []);
            w.WriteStartArray("items");
            foreach (var child in source.Collection?.Children ?? [])
            {
                WriteNode(w, child, ImportPath.Join(source.Name), report);
            }

            w.WriteEndArray();
            w.WriteStartArray("environments");
            foreach (var env in source.Environments)
            {
                w.WriteStartObject();
                w.WriteString("name", env.Name);
                WriteVars(w, "variables", env.Variables);
                w.WriteEndObject();
            }

            w.WriteEndArray();
            WriteVars(w, "globals", source.Globals);
            w.WriteStartArray("warnings");
            w.WriteEndArray();
            w.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <summary>Reads the collection JSON into an import bundle.</summary>
    /// <param name="json">The JSON text the plugin returned.</param>
    /// <param name="pluginName">The plugin name, prefixed to the plugin's own warnings.</param>
    /// <param name="fallbackName">The collection name used when the JSON has none.</param>
    /// <param name="context">The import context (identifiers and report).</param>
    /// <returns>The bundle.</returns>
    /// <exception cref="JsonException">The text is not JSON or the root is not an object.</exception>
    public static ImportBundle Read(string json, string pluginName, string fallbackName, ImportContext context)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new JsonException(Strings.PluginRunMustReturnObject);
        }

        var report = context.Report;
        foreach (var warning in Items(root, "warnings"))
        {
            if (warning.ValueKind == JsonValueKind.String)
            {
                report.Warning("", Strings.PluginImportWarning(pluginName, warning.GetString()));
            }
        }

        var name = ImportHelpers.SafeName(Str(root, "name"), fallbackName);
        var variables = ReadVars(root, "variables");
        var children = ReadItems(root, name, context);
        var environments = Items(root, "environments")
            .Where(e => e.ValueKind == JsonValueKind.Object)
            .Select(e => new EnvironmentDefinition(context.NewId(), ImportHelpers.SafeName(Str(e, "name"), "Environment"), ReadVars(e, "variables")))
            .ToList();
        ImportFolder? collection = children.Count == 0 && variables.Count == 0 && environments.Count > 0
            ? null
            : new ImportFolder(new FolderDefinition(context.NewId(), name, "", variables), children);
        return new ImportBundle(collection, [], environments, [], report);
    }

    private static void WriteNode(Utf8JsonWriter w, CollectionNode node, string parentPath, ImportReport report)
    {
        var path = ImportPath.Join(parentPath, node.Name);
        w.WriteStartObject();
        if (node.Kind == CollectionNodeKind.Folder)
        {
            w.WriteString("type", "folder");
            w.WriteString("name", node.Name);
            WriteVars(w, "variables", node.Folder!.Variables);
            w.WriteStartArray("items");
            foreach (var child in node.Children)
            {
                WriteNode(w, child, path, report);
            }

            w.WriteEndArray();
        }
        else
        {
            WriteRequest(w, node.Request!, path, report);
        }

        w.WriteEndObject();
    }

    private static void WriteRequest(Utf8JsonWriter w, HttpRequestDefinition request, string path, ImportReport report)
    {
        var parts = QueryStringSync.Parse(request.Url);
        w.WriteString("type", "request");
        w.WriteString("name", request.Name);
        w.WriteString("method", request.Method.ToText());
        w.WriteString("url", QueryStringSync.Compose(parts.Prefix, [.. request.QueryParams.Where(q => q.Enabled)], parts.Fragment));
        WriteVars(w, "headers", request.Headers);
        w.WritePropertyName("body");
        WriteBody(w, request.Body, path, report);
        w.WritePropertyName("auth");
        WriteAuth(w, request.Auth, path, report);
        w.WriteStartObject("scripts");
        WriteScript(w, "preRequest", request.Scripts.PreRequest);
        WriteScript(w, "postResponse", request.Scripts.PostResponse);
        w.WriteEndObject();
    }

    private static void WriteBody(Utf8JsonWriter w, RequestBody body, string path, ImportReport report)
    {
        w.WriteStartObject();
        switch (body.Kind)
        {
            case BodyKind.Raw:
                w.WriteString("kind", "raw");
                w.WriteString("contentType", body.ContentType switch
                {
                    RawContentType.Json => "application/json",
                    RawContentType.Xml => "application/xml",
                    RawContentType.Html => "text/html",
                    RawContentType.JavaScript => "application/javascript",
                    _ => "text/plain",
                });
                w.WriteString("text", body.Text);
                break;
            case BodyKind.UrlEncoded:
                w.WriteString("kind", "urlencoded");
                WriteFields(w, body.Fields);
                break;
            case BodyKind.FormData:
                w.WriteString("kind", "formdata");
                WriteFields(w, body.Fields);
                break;
            default:
                w.WriteString("kind", "none");
                if (body.Kind != BodyKind.None)
                {
                    report.Warning(path, Strings.PluginExportBodyNotExported(body.Kind, path));
                }

                break;
        }

        w.WriteEndObject();
    }

    private static void WriteAuth(Utf8JsonWriter w, RequestAuth auth, string path, ImportReport report)
    {
        w.WriteStartObject();
        switch (auth.Kind)
        {
            case AuthKind.Basic:
                w.WriteString("kind", "basic");
                w.WriteString("username", auth.Username);
                w.WriteString("password", auth.Password);
                break;
            case AuthKind.Bearer:
                w.WriteString("kind", "bearer");
                w.WriteString("token", auth.Token);
                break;
            case AuthKind.ApiKey:
                w.WriteString("kind", "apikey");
                w.WriteString("key", auth.Key);
                w.WriteString("value", auth.Value);
                w.WriteString("in", auth.Location == ApiKeyLocation.Query ? "query" : "header");
                break;
            default:
                w.WriteString("kind", "none");
                if (auth.Kind != AuthKind.None)
                {
                    report.Warning(path, Strings.PluginExportAuthNotExported(auth.Kind, path));
                }

                break;
        }

        w.WriteEndObject();
    }

    private static void WriteScript(Utf8JsonWriter w, string name, ScriptBlock block)
    {
        if (block.IsEmpty)
        {
            w.WriteNull(name);
            return;
        }

        w.WriteStartObject(name);
        w.WriteString("language", block.Language.ToText());
        w.WriteString("source", block.Source);
        w.WriteEndObject();
    }

    private static void WriteVars(Utf8JsonWriter w, string name, IReadOnlyList<KeyValueEntry> rows)
    {
        w.WriteStartArray(name);
        foreach (var row in rows)
        {
            w.WriteStartObject();
            w.WriteString("name", row.Key);
            w.WriteString("value", row.Value);
            w.WriteBoolean("enabled", row.Enabled);
            w.WriteEndObject();
        }

        w.WriteEndArray();
    }

    private static void WriteFields(Utf8JsonWriter w, IReadOnlyList<FormField> fields)
    {
        w.WriteStartArray("fields");
        foreach (var f in fields)
        {
            w.WriteStartObject();
            w.WriteString("name", f.Key);
            w.WriteString("value", f.Value);
            w.WriteBoolean("enabled", f.Enabled);
            w.WriteBoolean("isFile", f.Kind == FormFieldKind.File);
            w.WriteEndObject();
        }

        w.WriteEndArray();
    }

    private static List<ImportItem> ReadItems(JsonElement parent, string parentPath, ImportContext context)
    {
        var result = new List<ImportItem>();
        foreach (var item in Items(parent, "items"))
        {
            var type = Str(item, "type");
            if (item.ValueKind != JsonValueKind.Object || (type != "folder" && type != "request"))
            {
                context.Report.Skipped(parentPath, Strings.PluginImportUnsupportedItem(type ?? item.ValueKind.ToString(), parentPath));
            }
            else if (type == "folder")
            {
                var name = ImportHelpers.SafeName(Str(item, "name"), "Folder");
                var folder = new FolderDefinition(context.NewId(), name, "", ReadVars(item, "variables"));
                result.Add(new ImportFolder(folder, ReadItems(item, ImportPath.Join(parentPath, name), context)));
            }
            else
            {
                result.Add(new ImportRequest(ReadRequest(item, parentPath, context)));
            }
        }

        return result;
    }

    private static HttpRequestDefinition ReadRequest(JsonElement item, string parentPath, ImportContext context)
    {
        var report = context.Report;
        var methodText = Str(item, "method");
        var rawName = Str(item, "name");
        var path = ImportPath.Join(parentPath, rawName ?? "");
        var method = HttpMethodKind.Get;
        if (methodText is not null && !ImportHelpers.TryParseMethod(methodText, out method))
        {
            method = HttpMethodKind.Get;
            report.Warning(path, Strings.PluginImportUnsupportedMethod(methodText, path));
        }

        var (url, query) = ImportHelpers.SplitUrl(Str(item, "url") ?? "");
        var scripts = ScriptSet.Empty;
        if (item.TryGetProperty("scripts", out var s) && s.ValueKind == JsonValueKind.Object)
        {
            scripts = new ScriptSet(ReadScript(s, "preRequest", path, report), ReadScript(s, "postResponse", path, report));
        }

        return new HttpRequestDefinition(
            context.NewId(),
            ImportHelpers.SafeName(rawName, ImportHelpers.DescribeRequest(method, url)),
            method,
            url,
            query,
            ReadVars(item, "headers"),
            ReadBody(item, path, report),
            ReadAuth(item, path, report),
            RequestSettings.Default,
            scripts);
    }

    private static RequestBody ReadBody(JsonElement item, string path, ImportReport report)
    {
        if (!item.TryGetProperty("body", out var body) || body.ValueKind != JsonValueKind.Object)
        {
            return RequestBody.None;
        }

        var kind = Str(body, "kind") ?? "none";
        switch (kind)
        {
            case "none":
                return RequestBody.None;
            case "raw":
                var type = ImportHelpers.ContentTypeFromMime(Str(body, "contentType"));
                return RequestBody.Raw(type, Str(body, "text") ?? "");
            case "urlencoded":
                return RequestBody.UrlEncoded(ReadFields(body));
            case "formdata":
                return RequestBody.FormData(ReadFields(body));
            default:
                report.Warning(path, Strings.PluginImportUnsupportedBody(kind, path));
                return RequestBody.None;
        }
    }

    private static RequestAuth ReadAuth(JsonElement item, string path, ImportReport report)
    {
        if (!item.TryGetProperty("auth", out var auth) || auth.ValueKind != JsonValueKind.Object)
        {
            return RequestAuth.None;
        }

        var kind = Str(auth, "kind") ?? "none";
        switch (kind)
        {
            case "none":
                return RequestAuth.None;
            case "basic":
                return RequestAuth.None with { Kind = AuthKind.Basic, Username = Str(auth, "username") ?? "", Password = Str(auth, "password") ?? "" };
            case "bearer":
                return RequestAuth.None with { Kind = AuthKind.Bearer, Token = Str(auth, "token") ?? "" };
            case "apikey":
                return RequestAuth.None with
                {
                    Kind = AuthKind.ApiKey,
                    Key = Str(auth, "key") ?? "",
                    Value = Str(auth, "value") ?? "",
                    Location = Str(auth, "in") == "query" ? ApiKeyLocation.Query : ApiKeyLocation.Header,
                };
            default:
                report.Warning(path, Strings.PluginImportUnsupportedAuth(kind, path));
                return RequestAuth.None;
        }
    }

    private static ScriptBlock ReadScript(JsonElement scripts, string name, string path, ImportReport report)
    {
        if (!scripts.TryGetProperty(name, out var s) || s.ValueKind != JsonValueKind.Object)
        {
            return ScriptBlock.Empty;
        }

        var language = Str(s, "language");
        if (!ScriptLanguageExtensions.TryParse(language, out var parsed))
        {
            report.Warning(path, Strings.PluginImportUnsupportedScript(language ?? "", path));
            return ScriptBlock.Empty;
        }

        return new ScriptBlock(parsed, Str(s, "source") ?? "");
    }

    private static List<FormField> ReadFields(JsonElement body) =>
        [.. Items(body, "fields").Where(f => f.ValueKind == JsonValueKind.Object).Select(f => new FormField(
            Str(f, "name") ?? "",
            Str(f, "value") ?? "",
            Bool(f, "enabled"),
            f.TryGetProperty("isFile", out var isFile) && isFile.ValueKind == JsonValueKind.True ? FormFieldKind.File : FormFieldKind.Text))];

    private static List<KeyValueEntry> ReadVars(JsonElement parent, string name) =>
        [.. Items(parent, name).Where(v => v.ValueKind == JsonValueKind.Object)
            .Select(v => new KeyValueEntry(Str(v, "name") ?? "", Str(v, "value") ?? "", Bool(v, "enabled")))];

    private static IEnumerable<JsonElement> Items(JsonElement parent, string name) =>
        parent.ValueKind == JsonValueKind.Object && parent.TryGetProperty(name, out var array) && array.ValueKind == JsonValueKind.Array
            ? array.EnumerateArray()
            : [];

    private static string? Str(JsonElement parent, string name) =>
        parent.ValueKind == JsonValueKind.Object && parent.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String
            ? v.GetString()
            : null;

    private static bool Bool(JsonElement parent, string name) =>
        !(parent.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.False);
}
