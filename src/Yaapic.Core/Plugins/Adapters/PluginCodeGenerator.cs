using System.Text.Encodings.Web;
using System.Text.Json;
using Yaapic.Core.CodeGeneration;
using Yaapic.Core.Plugins.Catalog;
using Yaapic.Core.Plugins.Manifest;
using Yaapic.Core.Plugins.Runtime;
using Yaapic.Localization;

namespace Yaapic.Core.Plugins.Adapters;

/// <summary>A code generation target whose text comes from a plugin function (ADR 0033, "Extension points").</summary>
public sealed class PluginCodeGenerator : ICodeGenerator
{
    private static readonly string[] HashCommentLanguages = ["shell", "powershell", "python", "ruby", "yaml"];

    private readonly PluginEntry _plugin;
    private readonly CodeGeneratorContribution _contribution;
    private readonly PluginCallRunner _calls;

    /// <summary>Initializes a new instance of the <see cref="PluginCodeGenerator"/> class.</summary>
    /// <param name="plugin">The enabled plugin, with its manifest.</param>
    /// <param name="contribution">The manifest entry.</param>
    /// <param name="calls">Runs the plugin function.</param>
    public PluginCodeGenerator(PluginEntry plugin, CodeGeneratorContribution contribution, PluginCallRunner calls)
    {
        ArgumentNullException.ThrowIfNull(plugin);
        ArgumentNullException.ThrowIfNull(contribution);
        ArgumentNullException.ThrowIfNull(calls);
        _plugin = plugin;
        _contribution = contribution;
        _calls = calls;
    }

    /// <inheritdoc/>
    public string Id => PluginManifest.GlobalId(_plugin.Id, _contribution.Id);

    /// <inheritdoc/>
    public string DisplayName => $"{_contribution.Name} ({_plugin.Manifest?.Name ?? _plugin.Id})";

    /// <inheritdoc/>
    public string EditorLanguage => _contribution.EditorLanguage;

    /// <summary>Generates the text through the plugin; a failure becomes a comment block, never an exception.</summary>
    /// <param name="request">The request.</param>
    /// <returns>The text, ending with a newline.</returns>
    public string Generate(CodeRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        string? error;
        try
        {
            var result = _calls.RunAsync(_plugin, PluginCallKind.CodeGenerator, _contribution.Function, ToJson(request), CancellationToken.None)
                .GetAwaiter().GetResult();
            if (result.IsSuccess && result.ResultJson is { } json)
            {
                using var doc = JsonDocument.Parse(json);
                if (doc.RootElement.ValueKind == JsonValueKind.String)
                {
                    var text = doc.RootElement.GetString() ?? "";
                    return text.EndsWith('\n') ? text : text + "\n";
                }

                error = Strings.PluginRunMustReturnString;
            }
            else
            {
                error = result.Error ?? result.Status.ToString();
            }
        }
        catch (JsonException)
        {
            error = Strings.PluginRunMustReturnString;
        }

        var marker = HashCommentLanguages.Contains(EditorLanguage, StringComparer.Ordinal) ? "#" : "//";
        return $"{marker} {Strings.PluginRunFailed(_plugin.Id, error.ReplaceLineEndings(" "))}\n";
    }

    internal static string ToJson(CodeRequest request)
    {
        using var stream = new MemoryStream();
        using (var w = new Utf8JsonWriter(stream, new JsonWriterOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
        {
            w.WriteStartObject();
            w.WriteString("method", request.Method);
            w.WriteString("url", request.Url);
            w.WriteStartArray("headers");
            foreach (var h in request.Headers)
            {
                WritePair(w, h.Key, h.Value);
            }

            w.WriteEndArray();
            w.WritePropertyName("body");
            WriteBody(w, request.Body);
            w.WriteString("authNote", request.AuthNote);
            w.WriteEndObject();
        }

        return System.Text.Encoding.UTF8.GetString(stream.ToArray());
    }

    private static void WritePair(Utf8JsonWriter w, string name, string value)
    {
        w.WriteStartObject();
        w.WriteString("name", name);
        w.WriteString("value", value);
        w.WriteEndObject();
    }

    private static void WriteBody(Utf8JsonWriter w, CodeBody body)
    {
        w.WriteStartObject();
        switch (body)
        {
            case CodeBody.Text t:
                w.WriteString("kind", "text");
                w.WriteString("contentType", t.ContentType);
                w.WriteString("text", t.Content);
                break;
            case CodeBody.Form f:
                w.WriteString("kind", "form");
                w.WriteStartArray("fields");
                foreach (var field in f.Fields)
                {
                    WritePair(w, field.Key, field.Value);
                }

                w.WriteEndArray();
                break;
            case CodeBody.Multipart m:
                w.WriteString("kind", "multipart");
                w.WriteStartArray("parts");
                foreach (var part in m.Parts)
                {
                    w.WriteStartObject();
                    w.WriteString("name", part.Name);
                    w.WriteString("value", part.Value);
                    w.WriteString("filePath", part.FilePath);
                    w.WriteEndObject();
                }

                w.WriteEndArray();
                break;
            case CodeBody.File file:
                w.WriteString("kind", "file");
                w.WriteString("path", file.Path);
                w.WriteString("contentType", file.ContentType);
                break;
            default:
                w.WriteString("kind", "none");
                break;
        }

        w.WriteEndObject();
    }
}
