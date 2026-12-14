using System.Text;
using System.Text.Json;
using Yaapic.Core.Export;
using Yaapic.Core.Import;
using Yaapic.Core.Plugins.Catalog;
using Yaapic.Core.Plugins.Manifest;
using Yaapic.Core.Plugins.Packages;
using Yaapic.Core.Plugins.Runtime;
using Yaapic.Localization;

namespace Yaapic.Core.Plugins.Adapters;

/// <summary>An exporter whose files are produced by a plugin function (ADR 0033, "Extension points").</summary>
public sealed class PluginExporter : IExporter
{
    private readonly PluginEntry _plugin;
    private readonly ExporterContribution _contribution;
    private readonly PluginCallRunner _calls;

    /// <summary>Initializes a new instance of the <see cref="PluginExporter"/> class.</summary>
    /// <param name="plugin">The enabled plugin, with its manifest.</param>
    /// <param name="contribution">The manifest entry.</param>
    /// <param name="calls">Runs the plugin function.</param>
    public PluginExporter(PluginEntry plugin, ExporterContribution contribution, PluginCallRunner calls)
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
    public string FileExtension => _contribution.FileExtension;

    /// <inheritdoc/>
    public bool RequiresCollection => _contribution.RequiresCollection;

    /// <inheritdoc/>
    public ExportResult Export(ExportSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var report = new ImportReport();
        var input = PluginCollectionJson.Write(source, report);
        var result = _calls.RunAsync(_plugin, PluginCallKind.Export, _contribution.Function, input, CancellationToken.None)
            .GetAwaiter().GetResult();
        if (!result.IsSuccess || result.ResultJson is not { } json)
        {
            throw Failure(result.Error ?? result.Status.ToString());
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw Failure(Strings.PluginRunMustReturnObject);
            }

            var files = new List<ExportFile>();
            if (root.TryGetProperty("files", out var array) && array.ValueKind == JsonValueKind.Array)
            {
                foreach (var file in array.EnumerateArray())
                {
                    var name = Text(file, "name") ?? "";
                    if (name.Contains('/') || !PluginPackageRules.IsSafePath(name, out _))
                    {
                        throw Failure(Strings.PluginExportUnsafeFileName(name));
                    }

                    files.Add(new ExportFile(name, new UTF8Encoding(false).GetBytes(Text(file, "text") ?? "")));
                }
            }

            if (files.Count == 0)
            {
                throw Failure(Strings.PluginExportNoFile);
            }

            if (root.TryGetProperty("warnings", out var warnings) && warnings.ValueKind == JsonValueKind.Array)
            {
                foreach (var w in warnings.EnumerateArray().Where(w => w.ValueKind == JsonValueKind.String))
                {
                    report.Warning("", Strings.PluginImportWarning(_plugin.Manifest?.Name ?? _plugin.Id, w.GetString()));
                }
            }

            return new ExportResult(files, report);
        }
        catch (JsonException ex)
        {
            throw Failure(ex.Message);
        }
    }

    private static string? Text(JsonElement parent, string name) =>
        parent.ValueKind == JsonValueKind.Object && parent.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String
            ? v.GetString()
            : null;

    private ExportException Failure(string reason) => new(Strings.PluginRunFailed(_plugin.Id, reason.ReplaceLineEndings(" ")));
}
