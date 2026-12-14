using Yaapic.Core.CodeGeneration;
using Yaapic.Core.Export;
using Yaapic.Core.Import;
using Yaapic.Core.Plugins;
using Yaapic.Core.Plugins.Catalog;
using Yaapic.Core.Plugins.Manifest;

namespace Yaapic.TestDoubles;

/// <summary>An <see cref="IPluginContributions"/> whose lists the test sets and then announces with <see cref="Raise"/>.</summary>
public sealed class FakePluginContributions : IPluginContributions
{
    /// <inheritdoc/>
    public event EventHandler? Changed;

    /// <inheritdoc/>
    public IReadOnlyList<ICodeGenerator> CodeGenerators { get; set; } = [];

    /// <inheritdoc/>
    public IReadOnlyList<IImporter> Importers { get; set; } = [];

    /// <inheritdoc/>
    public IReadOnlyList<IExporter> Exporters { get; set; } = [];

    /// <inheritdoc/>
    public IReadOnlyList<PluginSnippet> Snippets { get; set; } = [];

    /// <inheritdoc/>
    public IReadOnlyList<PluginAuthChoice> AuthMethods { get; set; } = [];

    /// <summary>Raises <see cref="Changed"/>.</summary>
    public void Raise() => Changed?.Invoke(this, EventArgs.Empty);

    /// <inheritdoc/>
    public AuthMethodContribution? FindAuthMethod(string pluginId, string methodId, out PluginEntry? plugin)
    {
        plugin = null;
        return AuthMethods.FirstOrDefault(m => m.PluginId == pluginId && m.Method.Id == methodId)?.Method;
    }
}
