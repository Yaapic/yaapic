# M9-49: Core: plugin manager (install, approve, enable, remove)

Status: done
Platform: any
Depends on: M9-38

## Goal

The operations behind the manager view and the palette: prepare and perform an install from a package, approve, enable or disable,
remove and reload, each keeping the folders, `plugins.json` and the catalog consistent (ADR 0033, "Lifecycle"; ADR 0034, "Trust and
consent").

## Design decisions

- Read first: ADRs 0033 and 0034, M9-35 to M9-38.
- `src/Yaapic.Core/Plugins/PluginManager.cs` (sealed class): constructor `(PluginCatalog catalog, IPluginFolderStore folders,
  IPluginStateStore state, IPluginPackageReader reader, PluginManifestParser parser, IAppInfo app, Func<string?> workspaceId,
  TimeProvider time)`.
  - `Task<PluginInstallPlan> PrepareInstallAsync(string packagePath, PluginLocation target, CancellationToken ct)`: reads the package
    (`PluginPackageException` message -> plan with `Problems`), parses the manifest, checks the entry script exists and the range
    includes `app.Version`; `Workspace` target without a workspace -> problem "Open a workspace to install a plugin for it.".
    `PluginInstallPlan(PluginManifest? Manifest, PluginPackage? Package, PluginLocation Target, PluginInstallKind Kind,
    AppVersion? PreviousVersion, IReadOnlyList<string> NewHosts, IReadOnlyList<string> Problems)`; `bool CanInstall` = no problem;
    `PluginInstallKind`: `New`, `Update`, `Downgrade`, `Reinstall` (compared with the copy at the same target). A user install of an id
    already present in the workspace is allowed (the workspace copy then becomes `Conflict`); a workspace install of an id installed
    for the user is allowed too, with the warning "You also have this plugin installed for you; your copy will be used." in the
    plan's `IReadOnlyList<string> Warnings` (warnings never block).
  - `Task InstallAsync(PluginInstallPlan plan, CancellationToken ct)`: throws `InvalidOperationException` when `!CanInstall`; writes
    through `folders.InstallAsync`, then saves the approval (version, `PluginContentHash` of the package, granted = declared hosts,
    enabled, now), then `catalog.ReloadAsync`. If saving the state fails after the folder is written, the plugin stays
    `NeedsReview` (safe) and the exception propagates.
  - `Task ApproveAsync(PluginEntry entry, CancellationToken ct)`: only for `NeedsReview` with a manifest (else
    `InvalidOperationException`); saves an approval with the current hash and declared hosts, enabled; reloads.
  - `Task SetEnabledAsync(PluginEntry entry, bool enabled, CancellationToken ct)`: only for `Enabled`/`Disabled`; updates the flag;
    reloads.
  - `Task RemoveAsync(PluginEntry entry, CancellationToken ct)`: deletes the folder and the approval; reloads. Allowed in every state.
  - `Task ReloadAsync(CancellationToken ct)` = `catalog.ReloadAsync`.
  - Every state change loads `plugins.json`, changes one entry and saves it (no other entry touched).

## Out of scope

Dialogs and confirmation texts (M9-50), CLI (M9-53).

## Acceptance criteria

- [x] Tests in `Yaapic.Core.Tests/Plugins/PluginManagerTests.cs` with the in-memory stores, a fake package reader and a fixed app
  version: plan kinds (new, update, downgrade, reinstall); invalid package, incompatible range, missing entry, workspace target without
  workspace; install writes folder and approval and the plugin is `Enabled`; state save failure leaves it `NeedsReview`; approve;
  enable and disable; remove (folder and approval gone); approve on a non-`NeedsReview` entry throws; other approvals untouched.
- [x] Strings in both language files; architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(core): add the plugin manager`
