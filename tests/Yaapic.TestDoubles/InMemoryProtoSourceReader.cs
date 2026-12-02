using Yaapic.Core.Grpc.Proto;

namespace Yaapic.TestDoubles;

/// <summary>An <see cref="IProtoSourceReader"/> over a dictionary of virtual files, with <c>/</c> separators.</summary>
public sealed class InMemoryProtoSourceReader : IProtoSourceReader
{
    private readonly Dictionary<string, string> _files = new(StringComparer.Ordinal);

    /// <summary>Adds or replaces a file.</summary>
    /// <param name="path">The virtual path.</param>
    /// <param name="text">The content.</param>
    /// <returns>This reader.</returns>
    public InMemoryProtoSourceReader Add(string path, string text)
    {
        _files[path] = text;
        return this;
    }

    /// <inheritdoc />
    public Task<ProtoSource?> ReadAsync(string path, IReadOnlyList<string> searchDirectories, CancellationToken ct)
    {
        IEnumerable<string> candidates = searchDirectories.Count == 0
            ? [path]
            : searchDirectories.Select(d => (d.Replace('\\', '/') + "/" + path).TrimStart('/'));
        foreach (var candidate in candidates)
        {
            if (_files.TryGetValue(candidate, out var text))
            {
                return Task.FromResult<ProtoSource?>(new ProtoSource(candidate, text));
            }
        }

        return Task.FromResult<ProtoSource?>(null);
    }
}
