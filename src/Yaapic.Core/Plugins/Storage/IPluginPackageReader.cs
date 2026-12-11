using Yaapic.Core.Plugins.Packages;

namespace Yaapic.Core.Plugins.Storage;

/// <summary>Reads a <c>.yaapic-plugin</c> package.</summary>
public interface IPluginPackageReader
{
    /// <summary>Reads and checks a package file.</summary>
    /// <param name="path">The package path.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The package.</returns>
    /// <exception cref="PluginPackageException">The file is not a valid package.</exception>
    Task<PluginPackage> ReadAsync(string path, CancellationToken ct);
}
