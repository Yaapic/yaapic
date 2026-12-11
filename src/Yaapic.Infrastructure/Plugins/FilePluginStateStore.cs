using System.Text.Json;
using System.Text.Json.Serialization;
using Yaapic.Core.Plugins.State;
using Yaapic.Core.Storage;
using Yaapic.Infrastructure.Secrets;
using Yaapic.Infrastructure.Storage;

namespace Yaapic.Infrastructure.Plugins;

/// <summary>Stores the plugin approvals in <c>&lt;user data dir&gt;/Yaapic/plugins.json</c>: per user, outside every workspace.</summary>
/// <param name="userDataDirectory">Replaces the per-user data directory (tests); <see langword="null"/> for the real one.</param>
public sealed class FilePluginStateStore(string? userDataDirectory = null) : IPluginStateStore
{
    private const int FileVersion = 1;

    private readonly string _path = Path.Combine(userDataDirectory ?? DefaultVaultLocation.UserDataDirectory(), "Yaapic", "plugins.json");

    /// <inheritdoc />
    public async Task<IReadOnlyList<PluginApproval>> LoadAsync(CancellationToken ct)
    {
        try
        {
            if (!File.Exists(_path))
            {
                return [];
            }

            var file = JsonSerializer.Deserialize(await File.ReadAllTextAsync(_path, ct), PluginStateJsonContext.Default.PluginStateFileDto);
            if (file is not { Version: FileVersion, Plugins: { } plugins })
            {
                return [];
            }

            return plugins
                .Where(p => p.Key is not null && p.Version is not null && p.ContentHash is not null)
                .Select(p => new PluginApproval(p.Key!, p.Version!, p.ContentHash!, p.GrantedNetwork ?? [], p.Enabled, p.ApprovedAt))
                .ToList();
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    /// <inheritdoc />
    public async Task SaveAsync(IReadOnlyList<PluginApproval> approvals, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(approvals);
        var file = new PluginStateFileDto
        {
            Version = FileVersion,
            Plugins = approvals
                .OrderBy(a => a.Key, StringComparer.Ordinal)
                .Select(a => new PluginApprovalDto
                {
                    Key = a.Key,
                    Version = a.Version,
                    ContentHash = a.ContentHash,
                    GrantedNetwork = [.. a.GrantedNetwork],
                    Enabled = a.Enabled,
                    ApprovedAt = a.ApprovedAt,
                })
                .ToList(),
        };
        try
        {
            await WorkspaceFiles.WriteAtomicAsync(_path, JsonSerializer.Serialize(file, PluginStateJsonContext.Default.PluginStateFileDto) + "\n", ct, userOnly: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new StorageException($"Cannot write the plugin state: {ex.Message}", ex);
        }
    }
}

internal sealed class PluginStateFileDto
{
    public int Version { get; set; }

    public List<PluginApprovalDto>? Plugins { get; set; }
}

internal sealed class PluginApprovalDto
{
    public string? Key { get; set; }

    public string? Version { get; set; }

    public string? ContentHash { get; set; }

    public List<string>? GrantedNetwork { get; set; }

    public bool Enabled { get; set; }

    public DateTimeOffset ApprovedAt { get; set; }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, WriteIndented = true)]
[JsonSerializable(typeof(PluginStateFileDto))]
internal partial class PluginStateJsonContext : JsonSerializerContext;
