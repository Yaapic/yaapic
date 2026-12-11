namespace Yaapic.Core.Plugins.Packages;

/// <summary>The files of a plugin, read from a ZIP or a folder.</summary>
/// <param name="Files">The files.</param>
public sealed record PluginPackage(IReadOnlyList<PluginFile> Files)
{
    /// <summary>Gets the root <c>plugin.yaml</c>.</summary>
    /// <exception cref="InvalidOperationException">The package has no root <c>plugin.yaml</c>.</exception>
    public PluginFile Manifest =>
        Find(PluginPackageRules.ManifestFileName)
        ?? throw new InvalidOperationException("The package has no plugin.yaml at its root.");

    /// <summary>Finds a file by its path, ordinal comparison.</summary>
    /// <param name="path">The relative path.</param>
    /// <returns>The file, or <see langword="null"/> when absent.</returns>
    public PluginFile? Find(string path)
    {
        foreach (var file in Files)
        {
            if (string.Equals(file.Path, path, StringComparison.Ordinal))
            {
                return file;
            }
        }

        return null;
    }
}
