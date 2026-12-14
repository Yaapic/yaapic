using System.IO.Compression;
using Yaapic.Core.Plugins.Packages;
using Yaapic.Core.Plugins.Storage;

namespace Yaapic.Infrastructure.Plugins;

/// <summary>Writes a <c>.yaapic-plugin</c> ZIP that is byte-identical for the same package.</summary>
public sealed class ZipPluginPackageWriter : IPluginPackageWriter
{
    private static readonly DateTimeOffset FixedTime = new(2000, 1, 1, 0, 0, 0, TimeSpan.Zero);

    /// <inheritdoc />
    public async Task WriteAsync(PluginPackage package, string path, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(package);
        ArgumentNullException.ThrowIfNull(path);
        var temp = path + ".tmp-" + Guid.NewGuid().ToString("N");
        try
        {
            await using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, useAsync: true))
            await using (var archive = new ZipArchive(stream, ZipArchiveMode.Create))
            {
                foreach (var file in package.Files.OrderBy(f => f.Path, StringComparer.Ordinal))
                {
                    var entry = archive.CreateEntry(file.Path, CompressionLevel.Optimal);
                    entry.LastWriteTime = FixedTime;
                    await using var entryStream = await entry.OpenAsync(ct);
                    await entryStream.WriteAsync(file.Content, ct);
                }
            }

            File.Move(temp, path, overwrite: true);
        }
        finally
        {
            File.Delete(temp);
        }
    }
}
