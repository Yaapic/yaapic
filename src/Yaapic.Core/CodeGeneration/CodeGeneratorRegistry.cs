using Yaapic.Core.Plugins;

namespace Yaapic.Core.CodeGeneration;

/// <summary>The available code generators: the built-in ones, then those of the enabled plugins.</summary>
public sealed class CodeGeneratorRegistry
{
    private readonly IReadOnlyList<ICodeGenerator> _builtIn;
    private readonly IPluginContributions? _plugins;

    /// <summary>Initializes a new instance of the <see cref="CodeGeneratorRegistry"/> class.</summary>
    /// <param name="generators">The built-in generators, in display order.</param>
    /// <param name="plugins">The plugin contributions, or <see langword="null"/> without plugins.</param>
    /// <exception cref="ArgumentException">Two built-in generators share an id.</exception>
    public CodeGeneratorRegistry(IEnumerable<ICodeGenerator> generators, IPluginContributions? plugins = null)
    {
        ArgumentNullException.ThrowIfNull(generators);
        _builtIn = [.. generators];
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var g in _builtIn)
        {
            if (!ids.Add(g.Id))
            {
                throw new ArgumentException($"Duplicate code generator id '{g.Id}'.", nameof(generators));
            }
        }

        _plugins = plugins;
        if (plugins is not null)
        {
            plugins.Changed += (s, e) => Changed?.Invoke(this, e);
        }
    }

    /// <summary>Raised when the plugin generators changed.</summary>
    public event EventHandler? Changed;

    /// <summary>Gets the generators: built-ins first, then plugins, in registration order.</summary>
    public IReadOnlyList<ICodeGenerator> All => _plugins is null ? _builtIn : [.. _builtIn, .. _plugins.CodeGenerators];

    /// <summary>Finds a generator.</summary>
    /// <param name="id">The generator id.</param>
    /// <returns>The generator, or null when unknown.</returns>
    public ICodeGenerator? Find(string id) => All.FirstOrDefault(g => g.Id == id);
}
