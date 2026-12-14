using Yaapic.Core.Plugins.Packages;
using Yaapic.Core.Plugins.State;
using Yaapic.Core.Plugins.Storage;
using Yaapic.Infrastructure.Secrets;
using Yaapic.Localization;

namespace Yaapic.Infrastructure.Plugins;

/// <summary>Stores plugin folders in <c>&lt;user data dir&gt;/Yaapic/plugins</c> and <c>&lt;workspace&gt;/plugins</c>.</summary>
/// <param name="workspaceRoot">The workspace root, or <see langword="null"/> when none is open.</param>
/// <param name="userDataDirectory">Replaces the per-user data directory (tests); <see langword="null"/> for the real one.</param>
public sealed class FilePluginFolderStore(string? workspaceRoot, string? userDataDirectory = null) : IPluginFolderStore
{
    private readonly string _userRoot = Path.Combine(userDataDirectory ?? DefaultVaultLocation.UserDataDirectory(), "Yaapic", "plugins");

    private readonly string? _workspaceRoot = workspaceRoot is null ? null : Path.Combine(workspaceRoot, "plugins");

    /// <inheritdoc />
    public bool HasWorkspace => _workspaceRoot is not null;

    /// <summary>Gets or sets a test seam called once the old folder has been moved aside, before the new one is moved in.</summary>
    internal Action? AfterOldMoved { get; set; }

    /// <inheritdoc />
    public async Task<IReadOnlyList<PluginFolder>> ListAsync(CancellationToken ct)
    {
        var result = new List<PluginFolder>();
        await ListRootAsync(PluginLocation.User, _userRoot, result, ct);
        if (_workspaceRoot is not null)
        {
            await ListRootAsync(PluginLocation.Workspace, _workspaceRoot, result, ct);
        }

        return result;
    }

    /// <inheritdoc />
    public async Task InstallAsync(PluginLocation location, string pluginId, PluginPackage package, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(package);
        var target = PathOf(location, pluginId);
        var root = RootOf(location);
        var tempDir = Path.Combine(root, $".{pluginId}.tmp-{Guid.NewGuid():N}");
        var oldDir = Path.Combine(root, $".{pluginId}.old-{Guid.NewGuid():N}");
        var movedOld = false;
        try
        {
            await WriteFilesAsync(tempDir, package, ct);
            if (Directory.Exists(target))
            {
                Directory.Move(target, oldDir);
                movedOld = true;
            }

            AfterOldMoved?.Invoke();
            Directory.Move(tempDir, target);
        }
        catch
        {
            DeleteQuietly(tempDir);
            if (movedOld)
            {
                DeleteQuietly(target);
                Directory.Move(oldDir, target);
            }

            throw;
        }

        DeleteQuietly(oldDir);
    }

    /// <inheritdoc />
    public Task RemoveAsync(PluginLocation location, string pluginId, CancellationToken ct)
    {
        var target = PathOf(location, pluginId);
        if (Directory.Exists(target))
        {
            Directory.Delete(target, recursive: true);
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public string PathOf(PluginLocation location, string pluginId)
    {
        ArgumentException.ThrowIfNullOrEmpty(pluginId);
        if (pluginId[0] == '.' || pluginId != Path.GetFileName(pluginId) || !PluginPackageRules.IsSafePath(pluginId, out _))
        {
            throw new ArgumentException("The plugin id is not a safe folder name.", nameof(pluginId));
        }

        return Path.Combine(RootOf(location), pluginId);
    }

    private string RootOf(PluginLocation location) =>
        location == PluginLocation.User
            ? _userRoot
            : _workspaceRoot ?? throw new InvalidOperationException("No workspace is open.");

    private static async Task ListRootAsync(PluginLocation location, string root, List<PluginFolder> result, CancellationToken ct)
    {
        if (!Directory.Exists(root))
        {
            return;
        }

        var dirs = Directory.GetDirectories(root)
            .Select(d => (Path: d, Name: Path.GetFileName(d)))
            .Where(d => !d.Name.StartsWith('.') && !IsReparsePoint(d.Path))
            .OrderBy(d => d.Name, StringComparer.Ordinal);
        foreach (var (dir, name) in dirs)
        {
            result.Add(await ReadFolderAsync(location, name, dir, ct));
        }
    }

    /// <summary>Reads one plugin folder: its files, or the package-rule problems that stop it being read.</summary>
    /// <param name="location">The location recorded on the result.</param>
    /// <param name="name">The folder name.</param>
    /// <param name="dir">The folder path.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The folder.</returns>
    public static async Task<PluginFolder> ReadFolderAsync(PluginLocation location, string name, string dir, CancellationToken ct)
    {
        var listed = new List<(string Path, long Size)>();
        if (!Collect(dir, dir, listed))
        {
            return new PluginFolder(location, name, dir, null, [Strings.PluginPkgSymlink]);
        }

        var problems = PluginPackageRules.Check(listed);
        if (problems.Count > 0)
        {
            return new PluginFolder(location, name, dir, null, problems);
        }

        var files = new List<PluginFile>();
        foreach (var (path, _) in listed)
        {
            files.Add(new PluginFile(path, await File.ReadAllBytesAsync(Path.Combine(dir, path), ct)));
        }

        return new PluginFolder(location, name, dir, new PluginPackage(files), []);
    }

    // Returns false when a reparse point is found.
    private static bool Collect(string root, string dir, List<(string Path, long Size)> listed)
    {
        foreach (var entry in Directory.EnumerateFileSystemEntries(dir).Order(StringComparer.Ordinal))
        {
            if (IsReparsePoint(entry))
            {
                return false;
            }

            if (Directory.Exists(entry))
            {
                if (!Collect(root, entry, listed))
                {
                    return false;
                }
            }
            else
            {
                listed.Add((Path.GetRelativePath(root, entry).Replace('\\', '/'), new FileInfo(entry).Length));
            }
        }

        return true;
    }

    private static bool IsReparsePoint(string path) => new FileInfo(path).Attributes.HasFlag(FileAttributes.ReparsePoint);

    private static async Task WriteFilesAsync(string tempDir, PluginPackage package, CancellationToken ct)
    {
        var tempFull = Path.GetFullPath(tempDir) + Path.DirectorySeparatorChar;
        Directory.CreateDirectory(tempDir);
        foreach (var file in package.Files)
        {
            if (!PluginPackageRules.IsSafePath(file.Path, out var error))
            {
                throw new PluginPackageException(error);
            }

            var full = Path.GetFullPath(Path.Combine(tempDir, file.Path));
            if (!full.StartsWith(tempFull, StringComparison.Ordinal))
            {
                throw new PluginPackageException(Strings.PluginPkgPathDot(file.Path));
            }

            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            await File.WriteAllBytesAsync(full, file.Content.ToArray(), ct);
        }
    }

    private static void DeleteQuietly(string dir)
    {
        try
        {
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, recursive: true);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Best effort: a leftover dot folder is ignored by the listing.
        }
    }
}
