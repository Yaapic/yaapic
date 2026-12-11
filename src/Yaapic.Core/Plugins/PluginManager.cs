using System.Text;
using Yaapic.Core.Plugins.Catalog;
using Yaapic.Core.Plugins.Manifest;
using Yaapic.Core.Plugins.Packages;
using Yaapic.Core.Plugins.State;
using Yaapic.Core.Plugins.Storage;
using Yaapic.Core.Updates;
using Yaapic.Localization;

namespace Yaapic.Core.Plugins;

/// <summary>How an install relates to the copy already present at the same target.</summary>
public enum PluginInstallKind
{
    /// <summary>No copy at the target.</summary>
    New,

    /// <summary>The package is newer than the installed copy.</summary>
    Update,

    /// <summary>The package is older than the installed copy.</summary>
    Downgrade,

    /// <summary>The package has the installed version.</summary>
    Reinstall,
}

/// <summary>What installing a package would do, computed without touching the disk.</summary>
/// <param name="Manifest">The manifest, or <see langword="null"/> when it could not be read.</param>
/// <param name="Package">The package, or <see langword="null"/> when it could not be read.</param>
/// <param name="Target">Where it would be installed.</param>
/// <param name="Kind">How it relates to the copy at the target.</param>
/// <param name="PreviousVersion">The version of the copy at the target, if any.</param>
/// <param name="NewHosts">The declared network hosts not yet granted for this plugin at the target.</param>
/// <param name="Problems">Blocking problems.</param>
public sealed record PluginInstallPlan(
    PluginManifest? Manifest,
    PluginPackage? Package,
    PluginLocation Target,
    PluginInstallKind Kind,
    AppVersion? PreviousVersion,
    IReadOnlyList<string> NewHosts,
    IReadOnlyList<string> Problems)
{
    /// <summary>Gets the non-blocking remarks.</summary>
    public IReadOnlyList<string> Warnings { get; init; } = [];

    /// <summary>Gets a value indicating whether the plan has no problem.</summary>
    public bool CanInstall => Problems.Count == 0;
}

/// <summary>Installs, approves, enables and removes plugins, keeping folders, approvals and the catalog consistent.</summary>
/// <param name="catalog">The catalog.</param>
/// <param name="folders">The plugin folders.</param>
/// <param name="state">The approvals.</param>
/// <param name="reader">The package reader.</param>
/// <param name="parser">The manifest parser.</param>
/// <param name="app">The running application.</param>
/// <param name="workspaceId">Gives the id of the open workspace, or <see langword="null"/>.</param>
/// <param name="time">The clock.</param>
public sealed class PluginManager(
    PluginCatalog catalog,
    IPluginFolderStore folders,
    IPluginStateStore state,
    IPluginPackageReader reader,
    PluginManifestParser parser,
    IAppInfo app,
    Func<string?> workspaceId,
    TimeProvider time)
{
    /// <summary>Reads a package and works out what installing it would do.</summary>
    /// <param name="packagePath">The <c>.yaapic-plugin</c> file.</param>
    /// <param name="target">Where to install it.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The plan; its <see cref="PluginInstallPlan.Problems"/> say why it cannot be installed.</returns>
    public async Task<PluginInstallPlan> PrepareInstallAsync(string packagePath, PluginLocation target, CancellationToken ct)
    {
        PluginPackage package;
        try
        {
            package = await reader.ReadAsync(packagePath, ct).ConfigureAwait(false);
        }
        catch (PluginPackageException ex)
        {
            return Failed(null, null, target, [ex.Message]);
        }

        var file = package.Find(PluginPackageRules.ManifestFileName);
        if (file is null)
        {
            return Failed(null, package, target, [Strings.PluginPkgNoManifest]);
        }

        var result = parser.Parse(Encoding.UTF8.GetString(file.Content.Span));
        if (result.Manifest is not { } manifest)
        {
            return Failed(null, package, target, result.Errors);
        }

        var problems = new List<string>();
        if (manifest.Runtime is { } runtime && package.Find(runtime.Entry) is null)
        {
            problems.Add(Strings.PluginCatalogEntryMissing(runtime.Entry));
        }

        if (!manifest.YaapicRange.Includes(app.Version))
        {
            problems.Add(Strings.PluginCatalogNeedsYaapic(manifest.YaapicRange, app.Version));
        }

        var workspace = workspaceId();
        if (target == PluginLocation.Workspace && workspace is null)
        {
            problems.Add(Strings.PluginManagerOpenWorkspace);
        }

        await catalog.ReloadAsync(ct).ConfigureAwait(false);
        var existing = catalog.Plugins.FirstOrDefault(e =>
            e.Location == target && e.Manifest is not null && string.Equals(e.Id, manifest.Id, StringComparison.Ordinal));
        var previous = existing?.Manifest?.Version;
        var kind = previous is null ? PluginInstallKind.New
            : manifest.Version > previous ? PluginInstallKind.Update
            : manifest.Version < previous ? PluginInstallKind.Downgrade
            : PluginInstallKind.Reinstall;

        var granted = existing?.Approval?.GrantedNetwork ?? [];
        var newHosts = manifest.Network.Select(h => h.Text).Where(t => !granted.Contains(t, StringComparer.OrdinalIgnoreCase)).ToList();
        var warnings = new List<string>();
        if (target == PluginLocation.Workspace && catalog.Plugins.Any(e =>
            e.Location == PluginLocation.User && e.Manifest is not null && string.Equals(e.Id, manifest.Id, StringComparison.Ordinal)))
        {
            warnings.Add(Strings.PluginManagerAlsoUser);
        }

        return new PluginInstallPlan(manifest, package, target, kind, previous, newHosts, problems) { Warnings = warnings };
    }

    /// <summary>Installs a prepared package, approves it with the declared hosts and enables it.</summary>
    /// <param name="plan">The plan from <see cref="PrepareInstallAsync"/>.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>A task that completes when the catalog is up to date.</returns>
    /// <exception cref="InvalidOperationException">The plan has problems.</exception>
    public async Task InstallAsync(PluginInstallPlan plan, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(plan);
        if (!plan.CanInstall || plan.Manifest is not { } manifest || plan.Package is not { } package)
        {
            throw new InvalidOperationException("The plugin cannot be installed.");
        }

        await folders.InstallAsync(plan.Target, manifest.Id, package, ct).ConfigureAwait(false);
        try
        {
            var key = PluginStateKey.For(plan.Target, manifest.Id, workspaceId());
            await SaveAsync(Approval(key, manifest, PluginContentHash.Compute(package.Files), true), ct).ConfigureAwait(false);
        }
        finally
        {
            // Even when saving fails the new folder is on disk: show it as NeedsReview rather than leave the catalog stale.
            await catalog.ReloadAsync(CancellationToken.None).ConfigureAwait(false);
        }
    }

    /// <summary>Approves a plugin that needs review: current files, declared hosts, enabled.</summary>
    /// <param name="entry">The entry to approve.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>A task that completes when the catalog is up to date.</returns>
    /// <exception cref="InvalidOperationException">The entry is not <see cref="PluginState.NeedsReview"/> or has no manifest.</exception>
    public async Task ApproveAsync(PluginEntry entry, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (entry.State != PluginState.NeedsReview || entry.Manifest is not { } manifest || entry.ContentHash is not { } hash)
        {
            throw new InvalidOperationException("Only a plugin that needs review can be approved.");
        }

        if (entry.Location == PluginLocation.Workspace && workspaceId() is null)
        {
            throw new InvalidOperationException("Open the workspace to approve its plugins.");
        }

        await SaveAsync(Approval(entry.StateKey, manifest, hash, true), ct).ConfigureAwait(false);
        await catalog.ReloadAsync(ct).ConfigureAwait(false);
    }

    /// <summary>Switches an approved plugin on or off.</summary>
    /// <param name="entry">The entry.</param>
    /// <param name="enabled">The new flag.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>A task that completes when the catalog is up to date.</returns>
    /// <exception cref="InvalidOperationException">The entry is not enabled or disabled.</exception>
    public async Task SetEnabledAsync(PluginEntry entry, bool enabled, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (entry.State is not (PluginState.Enabled or PluginState.Disabled) || entry.Approval is not { } approval)
        {
            throw new InvalidOperationException("Only an approved plugin can be enabled or disabled.");
        }

        await SaveAsync(approval with { Enabled = enabled }, ct).ConfigureAwait(false);
        await catalog.ReloadAsync(ct).ConfigureAwait(false);
    }

    /// <summary>Deletes the plugin folder and its approval.</summary>
    /// <param name="entry">The entry, in any state.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>A task that completes when the catalog is up to date.</returns>
    public async Task RemoveAsync(PluginEntry entry, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(entry);
        await folders.RemoveAsync(entry.Location, entry.FolderName, ct).ConfigureAwait(false);
        var approvals = await state.LoadAsync(ct).ConfigureAwait(false);
        if (approvals.Any(a => a.Key == entry.StateKey))
        {
            await state.SaveAsync([.. approvals.Where(a => a.Key != entry.StateKey)], ct).ConfigureAwait(false);
        }

        await catalog.ReloadAsync(ct).ConfigureAwait(false);
    }

    /// <summary>Rescans the plugin folders.</summary>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>A task that completes when the catalog is up to date.</returns>
    public Task ReloadAsync(CancellationToken ct) => catalog.ReloadAsync(ct);

    private PluginApproval Approval(string key, PluginManifest manifest, string hash, bool enabled) =>
        new(key, manifest.Version.ToString(), hash, [.. manifest.Network.Select(h => h.Text)], enabled, time.GetUtcNow());

    private async Task SaveAsync(PluginApproval approval, CancellationToken ct)
    {
        var approvals = await state.LoadAsync(ct).ConfigureAwait(false);
        await state.SaveAsync([.. approvals.Where(a => a.Key != approval.Key), approval], ct).ConfigureAwait(false);
    }

    private static PluginInstallPlan Failed(PluginManifest? manifest, PluginPackage? package, PluginLocation target, IReadOnlyList<string> problems) =>
        new(manifest, package, target, PluginInstallKind.New, null, [], problems);
}
