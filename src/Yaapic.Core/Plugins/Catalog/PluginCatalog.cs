using System.Text;
using Yaapic.Core.Plugins.Manifest;
using Yaapic.Core.Plugins.Packages;
using Yaapic.Core.Plugins.State;
using Yaapic.Core.Plugins.Storage;
using Yaapic.Core.Updates;
using Yaapic.Localization;

namespace Yaapic.Core.Plugins.Catalog;

/// <summary>Scans the plugin folders, reads the manifests, applies the approvals and computes each plugin's state.</summary>
/// <param name="folders">The plugin folders.</param>
/// <param name="state">The approvals.</param>
/// <param name="parser">The manifest parser.</param>
/// <param name="app">The running application.</param>
/// <param name="workspaceId">Gives the id of the open workspace, or <see langword="null"/> when none is open.</param>
public sealed class PluginCatalog(
    IPluginFolderStore folders,
    IPluginStateStore state,
    PluginManifestParser parser,
    IAppInfo app,
    Func<string?> workspaceId)
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private IReadOnlyList<PluginEntry> _plugins = [];

    /// <summary>Raised after each reload, outside any lock.</summary>
    public event EventHandler? Changed;

    /// <summary>Gets the entries found by the last reload; the list is replaced atomically.</summary>
    public IReadOnlyList<PluginEntry> Plugins => Volatile.Read(ref _plugins);

    /// <summary>Gets or sets a value indicating whether workspace plugins are trusted (approved, enabled, nothing saved).</summary>
    public bool TrustWorkspace { get; set; }

    /// <summary>Finds the loaded entry of a plugin: the one that is not in conflict.</summary>
    /// <param name="pluginId">The plugin id.</param>
    /// <returns>The entry, or <see langword="null"/> when none.</returns>
    public PluginEntry? Find(string pluginId) =>
        Plugins.FirstOrDefault(e => e.State != PluginState.Conflict && string.Equals(e.Id, pluginId, StringComparison.Ordinal));

    /// <summary>Rescans the folders and recomputes every state; reloads requested meanwhile wait and run in turn.</summary>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>A task that completes when the catalog is up to date.</returns>
    public async Task ReloadAsync(CancellationToken ct)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var found = await folders.ListAsync(ct).ConfigureAwait(false);
            var approvals = (await state.LoadAsync(ct).ConfigureAwait(false)).ToDictionary(a => a.Key, StringComparer.Ordinal);
            Volatile.Write(ref _plugins, Build(found, approvals, workspaceId()));
        }
        finally
        {
            _gate.Release();
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private List<PluginEntry> Build(IReadOnlyList<PluginFolder> found, Dictionary<string, PluginApproval> approvals, string? workspace)
    {
        var entries = new List<PluginEntry>();
        var validUserIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var folder in found.OrderBy(f => f.Location))
        {
            var entry = Evaluate(folder, approvals, workspace, validUserIds);
            if (folder.Location == PluginLocation.User && entry.Manifest is not null
                && entry.State is not (PluginState.Invalid or PluginState.Incompatible))
            {
                validUserIds.Add(entry.Id);
            }

            entries.Add(entry);
        }

        return entries;
    }

    private PluginEntry Evaluate(PluginFolder folder, Dictionary<string, PluginApproval> approvals, string? workspace, HashSet<string> validUserIds)
    {
        var package = folder.Package;
        var hash = package is null ? null : PluginContentHash.Compute(package.Files);
        var (manifest, errors, warnings, incompatible) = ReadManifest(folder);
        var problems = new List<string>([.. folder.Problems, .. errors, .. warnings]);
        var id = manifest?.Id ?? folder.Name;
        var key = folder.Location == PluginLocation.Workspace && workspace is null
            ? $"workspace/-/{id}"
            : PluginStateKey.For(folder.Location, id, workspace);
        approvals.TryGetValue(key, out var approval);
        var granted = approval?.GrantedNetwork ?? [];
        var newHosts = manifest is null
            ? []
            : manifest.Network.Select(h => h.Text).Where(t => !granted.Contains(t, StringComparer.OrdinalIgnoreCase)).ToList();

        PluginEntry Make(PluginState s, string? reason, IReadOnlyList<string>? hosts = null) =>
            new(folder.Location, folder.Name, folder.Path, manifest, package, hash, s, reason, problems, approval, hosts ?? [], id, key);

        string? invalid = null;
        if (folder.Problems.Count > 0 || (errors.Count > 0 && !incompatible))
        {
            invalid = problems[0];
        }
        else if (manifest is not null && manifest.Id != folder.Name)
        {
            invalid = Strings.PluginCatalogFolderName(manifest.Id);
        }
        else if (manifest?.Runtime is { } runtime && package?.Find(runtime.Entry) is null)
        {
            invalid = Strings.PluginCatalogEntryMissing(runtime.Entry);
        }

        if (invalid is not null)
        {
            return Make(PluginState.Invalid, invalid);
        }

        if (incompatible)
        {
            return Make(PluginState.Incompatible, errors[0]);
        }

        if (manifest is null)
        {
            return Make(PluginState.Invalid, problems.FirstOrDefault());
        }

        if (!manifest.YaapicRange.Includes(app.Version))
        {
            return Make(PluginState.Incompatible, Strings.PluginCatalogNeedsYaapic(manifest.YaapicRange, app.Version));
        }

        if (folder.Location == PluginLocation.Workspace && validUserIds.Contains(id))
        {
            return Make(PluginState.Conflict, Strings.PluginCatalogConflict);
        }

        if (folder.Location == PluginLocation.Workspace && workspace is null)
        {
            return Make(PluginState.NeedsReview, Strings.PluginCatalogOpenWorkspace, newHosts);
        }

        if (folder.Location == PluginLocation.Workspace && TrustWorkspace)
        {
            return Make(PluginState.Enabled, null);
        }

        if (approval is null)
        {
            return Make(PluginState.NeedsReview, Strings.PluginCatalogNotApproved, newHosts);
        }

        if (!string.Equals(approval.ContentHash, hash, StringComparison.Ordinal))
        {
            return Make(PluginState.NeedsReview, Strings.PluginCatalogChanged, newHosts);
        }

        if (newHosts.Count > 0)
        {
            return Make(PluginState.NeedsReview, Strings.PluginCatalogNewHosts, newHosts);
        }

        return Make(approval.Enabled ? PluginState.Enabled : PluginState.Disabled, null);
    }

    private PluginManifestResult ReadManifest(PluginFolder folder)
    {
        if (folder.Package is null)
        {
            return new PluginManifestResult(null, [], [], false);
        }

        var file = folder.Package.Find(PluginPackageRules.ManifestFileName);
        return file is null
            ? new PluginManifestResult(null, [Strings.PluginPkgNoManifest], [], false)
            : parser.Parse(Encoding.UTF8.GetString(file.Content.Span));
    }
}
