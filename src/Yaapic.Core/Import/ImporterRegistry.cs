using Yaapic.Core.Plugins;

namespace Yaapic.Core.Import;

/// <summary>The known importers, built-ins then plugins, and the detection of the format of an input.</summary>
public sealed class ImporterRegistry
{
    private readonly IReadOnlyList<IImporter> _builtIn;
    private readonly IPluginContributions? _plugins;

    /// <summary>Initializes a new instance of the <see cref="ImporterRegistry"/> class.</summary>
    /// <param name="importers">The built-in importers.</param>
    /// <param name="plugins">The plugin contributions, or <see langword="null"/> without plugins.</param>
    public ImporterRegistry(IEnumerable<IImporter> importers, IPluginContributions? plugins = null)
    {
        _builtIn = [.. importers];
        _plugins = plugins;
        if (plugins is not null)
        {
            plugins.Changed += (s, e) => Changed?.Invoke(this, e);
        }
    }

    /// <summary>Raised when the plugin importers changed.</summary>
    public event EventHandler? Changed;

    /// <summary>Gets the importers: built-ins first, then plugins.</summary>
    public IReadOnlyList<IImporter> Importers => _plugins is null ? _builtIn : [.. _builtIn, .. _plugins.Importers];

    /// <summary>Finds an importer by identifier.</summary>
    /// <param name="id">The importer identifier.</param>
    /// <returns>The importer, or <see langword="null"/> when none has this identifier.</returns>
    public IImporter? Find(string id) => Importers.FirstOrDefault(i => i.Id == id);

    /// <summary>Lists the importers that may read the input, the most confident first.</summary>
    /// <param name="input">The input to inspect.</param>
    /// <returns>
    /// The matching importers; a <see cref="IImporter.Sniff"/> that throws counts as no match. Plugin importers are only
    /// sniffed when no built-in importer is <see cref="ImportConfidence.Certain"/>.
    /// </returns>
    public IReadOnlyList<IImporter> Detect(ImportInput input)
    {
        var found = Sniff(_builtIn, input);
        if (_plugins is not null && !found.Any(x => x.Confidence == ImportConfidence.Certain))
        {
            found.AddRange(Sniff(_plugins.Importers, input));
        }

        return [.. found.OrderByDescending(x => x.Confidence).Select(x => x.Importer)];
    }

    private static List<(IImporter Importer, ImportConfidence Confidence)> Sniff(IEnumerable<IImporter> importers, ImportInput input) =>
        [.. importers.Select(i => (Importer: i, Confidence: SafeSniff(i, input))).Where(x => x.Confidence != ImportConfidence.None)];

    private static ImportConfidence SafeSniff(IImporter importer, ImportInput input)
    {
        try
        {
            return importer.Sniff(input);
        }
        catch (Exception)
        {
            return ImportConfidence.None;
        }
    }
}
