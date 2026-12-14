using System.Text.Encodings.Web;
using System.Text.Json;
using Yaapic.Core.Import;
using Yaapic.Core.Plugins.Catalog;
using Yaapic.Core.Plugins.Manifest;
using Yaapic.Core.Plugins.Runtime;
using Yaapic.Localization;

namespace Yaapic.Core.Plugins.Adapters;

/// <summary>An importer whose format is read by a plugin function (ADR 0033, "Extension points").</summary>
public sealed class PluginImporter : IImporter
{
    private readonly PluginEntry _plugin;
    private readonly ImporterContribution _contribution;
    private readonly PluginCallRunner _calls;

    /// <summary>Initializes a new instance of the <see cref="PluginImporter"/> class.</summary>
    /// <param name="plugin">The enabled plugin, with its manifest.</param>
    /// <param name="contribution">The manifest entry.</param>
    /// <param name="calls">Runs the plugin functions.</param>
    public PluginImporter(PluginEntry plugin, ImporterContribution contribution, PluginCallRunner calls)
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
    public ImportConfidence Sniff(ImportInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (_contribution.Sniff is not { } function)
        {
            return ImportConfidence.None;
        }

        try
        {
            var result = _calls.RunAsync(_plugin, PluginCallKind.Sniff, function, ToJson(input), CancellationToken.None).GetAwaiter().GetResult();
            if (!result.IsSuccess || result.ResultJson is not { } json)
            {
                return ImportConfidence.None;
            }

            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.ValueKind == JsonValueKind.String
                ? doc.RootElement.GetString() switch
                {
                    "certain" => ImportConfidence.Certain,
                    "possible" => ImportConfidence.Possible,
                    _ => ImportConfidence.None,
                }
                : ImportConfidence.None;
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            return ImportConfidence.None;
        }
    }

    /// <inheritdoc/>
    public ImportBundle Import(ImportInput input, ImportContext context)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(context);
        var result = _calls.RunAsync(_plugin, PluginCallKind.Import, _contribution.Function, ToJson(input), CancellationToken.None)
            .GetAwaiter().GetResult();
        if (!result.IsSuccess || result.ResultJson is not { } json)
        {
            throw Failure(result.Error ?? result.Status.ToString());
        }

        try
        {
            return PluginCollectionJson.Read(json, _plugin.Manifest?.Name ?? _plugin.Id, input.Name, context);
        }
        catch (JsonException ex)
        {
            throw Failure(ex.Message, ex);
        }
    }

    private ImportException Failure(string reason, Exception? inner = null)
    {
        var message = Strings.PluginRunFailed(_plugin.Id, reason.ReplaceLineEndings(" "));
        return inner is null ? new ImportException(message) : new ImportException(message, inner);
    }

    internal static string ToJson(ImportInput input)
    {
        using var stream = new MemoryStream();
        using (var w = new Utf8JsonWriter(stream, new JsonWriterOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
        {
            w.WriteStartObject();
            w.WriteString("name", input.Name);
            w.WriteStartArray("files");
            foreach (var file in input.Files)
            {
                w.WriteStartObject();
                w.WriteString("path", file.Path);
                w.WriteString("text", file.Text);
                w.WriteEndObject();
            }

            w.WriteEndArray();
            w.WriteEndObject();
        }

        return System.Text.Encoding.UTF8.GetString(stream.ToArray());
    }
}
