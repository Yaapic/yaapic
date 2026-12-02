using System.Text;
using Yaapic.Core.Grpc.Proto;
using Yaapic.Localization;

namespace Yaapic.Infrastructure.Grpc;

/// <summary>Reads <c>.proto</c> files from the file system, resolving relative paths against the workspace (ADR 0027).</summary>
/// <param name="workspaceRoot">The workspace folder that relative paths and search directories resolve against.</param>
public sealed class FileProtoSourceReader(string workspaceRoot) : IProtoSourceReader
{
    private const long MaxBytes = 4 * 1024 * 1024;

    /// <inheritdoc />
    /// <exception cref="IOException">The file is larger than 4 MiB.</exception>
    public async Task<ProtoSource?> ReadAsync(string path, IReadOnlyList<string> searchDirectories, CancellationToken ct)
    {
        var name = path.Replace('\\', '/');
        IEnumerable<string> candidates = searchDirectories.Count == 0
            ? [Path.GetFullPath(name, workspaceRoot)]
            : searchDirectories.Select(d => Path.GetFullPath(name, Path.GetFullPath(d, workspaceRoot)));
        foreach (var full in candidates)
        {
            var info = new FileInfo(full);
            if (!info.Exists)
                continue;
            if (info.Length > MaxBytes)
                throw new IOException(Strings.ProtoFileLargerThanLimit(path));
            var bytes = await File.ReadAllBytesAsync(full, ct).ConfigureAwait(false);
            // GetString keeps a BOM, so strip it explicitly.
            var text = new UTF8Encoding(false).GetString(bytes).TrimStart('﻿');
            return new ProtoSource(full, text);
        }

        return null;
    }
}
