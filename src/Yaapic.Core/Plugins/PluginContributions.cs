using Yaapic.Core.CodeGeneration;
using Yaapic.Core.Export;
using Yaapic.Core.Import;
using Yaapic.Core.Plugins.Adapters;
using Yaapic.Core.Plugins.Catalog;
using Yaapic.Core.Plugins.Manifest;
using Yaapic.Core.Plugins.Runtime;

namespace Yaapic.Core.Plugins;

/// <summary>Rebuilds the contributions of the enabled plugins each time the catalog changes.</summary>
public sealed class PluginContributions : IPluginContributions
{
    private sealed record Snapshot(
        IReadOnlyList<ICodeGenerator> CodeGenerators,
        IReadOnlyList<IImporter> Importers,
        IReadOnlyList<IExporter> Exporters,
        IReadOnlyList<PluginSnippet> Snippets,
        IReadOnlyList<PluginAuthChoice> AuthMethods,
        IReadOnlyList<PluginEntry> Plugins);

    private readonly PluginCallRunner _calls;
    private Snapshot _snapshot = new([], [], [], [], [], []);

    /// <summary>Initializes a new instance of the <see cref="PluginContributions"/> class.</summary>
    /// <param name="catalog">The plugin catalog, followed live.</param>
    /// <param name="calls">Runs the plugin functions behind the scripted contributions.</param>
    public PluginContributions(PluginCatalog catalog, PluginCallRunner calls)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(calls);
        _calls = calls;
        catalog.Changed += (_, _) =>
        {
            Volatile.Write(ref _snapshot, Build(catalog.Plugins));
            Changed?.Invoke(this, EventArgs.Empty);
        };
        _snapshot = Build(catalog.Plugins);
    }

    /// <inheritdoc/>
    public event EventHandler? Changed;

    /// <inheritdoc/>
    public IReadOnlyList<ICodeGenerator> CodeGenerators => Current.CodeGenerators;

    /// <inheritdoc/>
    public IReadOnlyList<IImporter> Importers => Current.Importers;

    /// <inheritdoc/>
    public IReadOnlyList<IExporter> Exporters => Current.Exporters;

    /// <inheritdoc/>
    public IReadOnlyList<PluginSnippet> Snippets => Current.Snippets;

    /// <inheritdoc/>
    public IReadOnlyList<PluginAuthChoice> AuthMethods => Current.AuthMethods;

    private Snapshot Current => Volatile.Read(ref _snapshot);

    /// <inheritdoc/>
    public AuthMethodContribution? FindAuthMethod(string pluginId, string methodId, out PluginEntry? plugin)
    {
        plugin = Current.Plugins.FirstOrDefault(p => string.Equals(p.Id, pluginId, StringComparison.Ordinal));
        var method = plugin?.Manifest?.Contributes.AuthMethods.FirstOrDefault(m => string.Equals(m.Id, methodId, StringComparison.Ordinal));
        if (method is null)
        {
            plugin = null;
        }

        return method;
    }

    private Snapshot Build(IReadOnlyList<PluginEntry> entries)
    {
        var enabled = entries.Where(e => e.State == PluginState.Enabled && e.Manifest is not null).ToList();
        return new Snapshot(
            [.. enabled.SelectMany(CodeGeneratorsOf)],
            [.. enabled.SelectMany(ImportersOf)],
            [.. enabled.SelectMany(ExportersOf)],
            [.. enabled.SelectMany(e => e.Manifest!.Contributes.Snippets.Select(s => new PluginSnippet(e.Manifest.Name, s)))],
            [.. enabled.SelectMany(e => e.Manifest!.Contributes.AuthMethods.Select(m => new PluginAuthChoice(e.Id, e.Manifest.Name, m)))],
            enabled);
    }

    private IEnumerable<ICodeGenerator> CodeGeneratorsOf(PluginEntry plugin) =>
        plugin.Manifest!.Contributes.CodeGenerators.Select(c => new PluginCodeGenerator(plugin, c, _calls));

    private IEnumerable<IImporter> ImportersOf(PluginEntry plugin) =>
        plugin.Manifest!.Contributes.Importers.Select(i => new PluginImporter(plugin, i, _calls));

    private IEnumerable<IExporter> ExportersOf(PluginEntry plugin) =>
        plugin.Manifest!.Contributes.Exporters.Select(e => new PluginExporter(plugin, e, _calls));
}
