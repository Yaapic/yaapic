using System.IO.Compression;
using Yaapic.Core.Plugins.Packages;
using Yaapic.Core.Plugins.Storage;
using Yaapic.Localization;

namespace Yaapic.Infrastructure.Plugins;

/// <summary>Reads a <c>.yaapic-plugin</c> ZIP with the ADR 0034 checks.</summary>
public sealed class ZipPluginPackageReader : IPluginPackageReader
{
    private const int UnixTypeMask = 0xF000;
    private const int UnixSymlink = 0xA000;

    /// <inheritdoc />
    public async Task<PluginPackage> ReadAsync(string path, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(path);
        try
        {
            await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, useAsync: true);
            using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
            return await ReadEntriesAsync(archive, ct);
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or NotSupportedException or UnauthorizedAccessException)
        {
            throw new PluginPackageException(Strings.PluginPkgNotAPackage);
        }
    }

    private static async Task<PluginPackage> ReadEntriesAsync(ZipArchive archive, CancellationToken ct)
    {
        var entries = archive.Entries;
        if (entries.Count > PluginPackageRules.MaxFiles)
        {
            throw new PluginPackageException(Strings.PluginPkgTooManyFiles);
        }

        var files = new List<PluginFile>();
        long total = 0;
        foreach (var entry in entries)
        {
            if (entry.FullName.EndsWith('/'))
            {
                continue;
            }

            if (!PluginPackageRules.IsSafePath(entry.FullName, out var error))
            {
                throw new PluginPackageException(error);
            }

            if (((entry.ExternalAttributes >> 16) & UnixTypeMask) == UnixSymlink)
            {
                throw new PluginPackageException(Strings.PluginPkgSymlink);
            }

            if (entry.Length / Math.Max(entry.CompressedLength, 1) > PluginPackageRules.MaxCompressionRatio)
            {
                throw new PluginPackageException(Strings.PluginPkgSuspiciousRatio(entry.FullName));
            }

            var content = await InflateAsync(entry, PluginPackageRules.MaxTotalBytes - total, ct);
            total += content.Length;
            files.Add(new PluginFile(entry.FullName, content));
        }

        var problems = PluginPackageRules.Check([.. files.Select(f => (f.Path, (long)f.Content.Length))]);
        return problems.Count > 0 ? throw new PluginPackageException(string.Join(" ", problems)) : new PluginPackage(files);
    }

    // Stops at the limits whatever the entry header claims.
    private static async Task<byte[]> InflateAsync(ZipArchiveEntry entry, long remainingTotal, CancellationToken ct)
    {
        var limit = Math.Min(PluginPackageRules.MaxFileBytes, remainingTotal);
        await using var input = await entry.OpenAsync(ct);
        using var output = new MemoryStream();
        var buffer = new byte[81920];
        int read;
        while ((read = await input.ReadAsync(buffer, ct)) > 0)
        {
            if (output.Length + read > limit)
            {
                throw new PluginPackageException(output.Length + read > PluginPackageRules.MaxFileBytes
                    ? Strings.PluginPkgFileTooLarge(entry.FullName)
                    : Strings.PluginPkgTooLarge);
            }

            output.Write(buffer, 0, read);
        }

        return output.ToArray();
    }
}
