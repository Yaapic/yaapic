using Yaapic.Core.Plugins.Packages;

namespace Yaapic.Core.Plugins.Storage;

/// <summary>Writes a <c>.yaapic-plugin</c> package.</summary>
public interface IPluginPackageWriter
{
    /// <summary>Writes a package deterministically.</summary>
    /// <param name="package">The files.</param>
    /// <param name="path">The target path.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>A task that completes when the file is written.</returns>
    Task WriteAsync(PluginPackage package, string path, CancellationToken ct);
}
