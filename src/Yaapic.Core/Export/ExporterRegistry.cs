using Yaapic.Core.Plugins;

namespace Yaapic.Core.Export;

/// <summary>The known exporters: the built-in ones, then those of the enabled plugins.</summary>
public sealed class ExporterRegistry
{
    private readonly IReadOnlyList<IExporter> _builtIn;
    private readonly IPluginContributions? _plugins;

    /// <summary>Initializes a new instance of the <see cref="ExporterRegistry"/> class.</summary>
    /// <param name="exporters">The built-in exporters.</param>
    /// <param name="plugins">The plugin contributions, or <see langword="null"/> without plugins.</param>
    public ExporterRegistry(IEnumerable<IExporter> exporters, IPluginContributions? plugins = null)
    {
        _builtIn = [.. exporters];
        _plugins = plugins;
        if (plugins is not null)
        {
            plugins.Changed += (s, e) => Changed?.Invoke(this, e);
        }
    }

    /// <summary>Raised when the plugin exporters changed.</summary>
    public event EventHandler? Changed;

    /// <summary>Gets the exporters: built-ins first, then plugins.</summary>
    public IReadOnlyList<IExporter> Exporters => _plugins is null ? _builtIn : [.. _builtIn, .. _plugins.Exporters];

    /// <summary>Finds an exporter by identifier.</summary>
    /// <param name="id">The exporter identifier.</param>
    /// <returns>The exporter, or <see langword="null"/> when none has this identifier.</returns>
    public IExporter? Find(string id) => Exporters.FirstOrDefault(e => e.Id == id);
}
