using System.Collections.Concurrent;
using Yaapic.Core.Storage;
using Yaapic.Domain.Flows;

namespace Yaapic.Infrastructure.Storage;

/// <summary>Stores flows as <c>flows/*.flow.yaml</c> files in a workspace.</summary>
/// <param name="workspaceRoot">The workspace root directory.</param>
public sealed class FileFlowStore(string workspaceRoot) : IFlowStore
{
    private const string Extension = ".flow.yaml";
    private readonly string _directory = Path.Combine(workspaceRoot, "flows");
    private readonly ConcurrentDictionary<Guid, string> _paths = [];

    /// <inheritdoc />
    public async Task<FlowListing> ListAsync(CancellationToken ct)
    {
        var warnings = new List<string>();
        var found = new Dictionary<Guid, (FlowDefinition Flow, string Path)>();
        try
        {
            if (Directory.Exists(_directory))
            {
                var files = Directory.EnumerateFiles(_directory, "*" + Extension, SearchOption.TopDirectoryOnly)
                    .OrderBy(f => Path.GetFileName(f), StringComparer.Ordinal);
                foreach (var file in files)
                {
                    var name = Path.GetFileName(file);
                    try
                    {
                        var (flow, fileWarnings) = FlowYamlSerializer.Deserialize(await File.ReadAllTextAsync(file, ct), name);
                        if (found.TryAdd(flow.Id, (flow, file)))
                        {
                            warnings.AddRange(fileWarnings);
                        }
                        else
                        {
                            warnings.Add($"{name}: duplicate flow id, file skipped.");
                        }
                    }
                    catch (StorageException ex)
                    {
                        warnings.Add($"{name}: {ex.Message}");
                    }
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new StorageException($"Cannot read '{_directory}': {ex.Message}", ex);
        }

        _paths.Clear();
        foreach (var (id, entry) in found)
        {
            _paths[id] = entry.Path;
        }

        return new FlowListing(
            [.. found.Values.Select(e => e.Flow).OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase).ThenBy(f => f.Id)],
            warnings);
    }

    /// <inheritdoc />
    public async Task SaveAsync(FlowDefinition flow, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(flow);
        if (_paths.IsEmpty)
        {
            await ListAsync(ct);
        }

        try
        {
            var slug = WorkspaceFiles.Slugify(flow.Name, "flow");
            var path = Path.Combine(_directory, slug + Extension);
            for (var n = 2; _paths.Any(p => p.Key != flow.Id && IsSamePath(p.Value, path)); n++)
            {
                path = Path.Combine(_directory, $"{slug}-{n}{Extension}");
            }

            await WorkspaceFiles.WriteAtomicAsync(path, FlowYamlSerializer.Serialize(flow), ct);
            if (_paths.TryGetValue(flow.Id, out var old) && !IsSamePath(old, path))
            {
                File.Delete(old);
            }

            _paths[flow.Id] = path;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new StorageException($"Cannot write flow '{flow.Name}': {ex.Message}", ex);
        }
    }

    /// <inheritdoc />
    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        if (_paths.IsEmpty)
        {
            await ListAsync(ct);
        }

        if (!_paths.Remove(id, out var path))
        {
            return;
        }

        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new StorageException($"Cannot delete '{path}': {ex.Message}", ex);
        }
    }

    private static bool IsSamePath(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}
