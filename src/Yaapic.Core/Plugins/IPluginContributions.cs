using Yaapic.Core.CodeGeneration;
using Yaapic.Core.Export;
using Yaapic.Core.Import;
using Yaapic.Core.Plugins.Catalog;
using Yaapic.Core.Plugins.Manifest;

namespace Yaapic.Core.Plugins;

/// <summary>A snippet contributed by a plugin.</summary>
/// <param name="PluginName">The display name of the plugin.</param>
/// <param name="Snippet">The snippet.</param>
public sealed record PluginSnippet(string PluginName, SnippetContribution Snippet);

/// <summary>An authentication method contributed by a plugin, as offered in the Auth tab.</summary>
/// <param name="PluginId">The plugin id.</param>
/// <param name="PluginName">The display name of the plugin.</param>
/// <param name="Method">The method.</param>
public sealed record PluginAuthChoice(string PluginId, string PluginName, AuthMethodContribution Method);

/// <summary>What the currently <see cref="PluginState.Enabled"/> plugins contribute; it follows the plugin catalog live.</summary>
public interface IPluginContributions
{
    /// <summary>Raised after the contributions were rebuilt.</summary>
    event EventHandler? Changed;

    /// <summary>Gets the code generators of the enabled plugins.</summary>
    IReadOnlyList<ICodeGenerator> CodeGenerators { get; }

    /// <summary>Gets the importers of the enabled plugins.</summary>
    IReadOnlyList<IImporter> Importers { get; }

    /// <summary>Gets the exporters of the enabled plugins.</summary>
    IReadOnlyList<IExporter> Exporters { get; }

    /// <summary>Gets the snippets of the enabled plugins.</summary>
    IReadOnlyList<PluginSnippet> Snippets { get; }

    /// <summary>Gets the authentication methods of the enabled plugins.</summary>
    IReadOnlyList<PluginAuthChoice> AuthMethods { get; }

    /// <summary>Finds an authentication method of an enabled plugin.</summary>
    /// <param name="pluginId">The plugin id.</param>
    /// <param name="methodId">The method id.</param>
    /// <param name="plugin">The plugin entry when found.</param>
    /// <returns>The method, or <see langword="null"/> when the plugin is not enabled or has no such method.</returns>
    AuthMethodContribution? FindAuthMethod(string pluginId, string methodId, out PluginEntry? plugin);
}
