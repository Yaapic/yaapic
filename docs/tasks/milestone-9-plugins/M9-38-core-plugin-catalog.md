# M9-38: Core: plugin catalog and states

Status: done
Platform: any
Depends on: M9-34, M9-35, M9-36, M9-37

## Goal

One place that scans the plugin folders, parses manifests, applies the approvals and computes each plugin's state, and tells the rest
of Yaapic when the set changes (ADR 0033, "States", "Lifecycle"; ADR 0034, "Trust and consent").

## Design decisions

- Read first: ADRs 0033 and 0034, M9-33 to M9-37, `src/Yaapic.Core/Updates/IAppInfo.cs` (`AppVersion`).
- `src/Yaapic.Core/Plugins/PluginState.cs`: enum `Enabled`, `Disabled`, `NeedsReview`, `Incompatible`, `Invalid`, `Conflict`.
- `src/Yaapic.Core/Plugins/PluginEntry.cs` (sealed record): `PluginLocation Location`, `string FolderName`, `string FolderPath`,
  `PluginManifest? Manifest`, `PluginPackage? Package`, `string? ContentHash`, `PluginState State`, `string? Reason` (one line for the
  list), `IReadOnlyList<string> Problems` (errors then warnings), `PluginApproval? Approval`, `IReadOnlyList<string> NewHosts`
  (declared hosts not granted), `string Id` (manifest id, else the folder name), `string StateKey`.
- `src/Yaapic.Core/Plugins/PluginCatalog.cs` (sealed class): constructor `(IPluginFolderStore folders, IPluginStateStore state,
  PluginManifestParser parser, IAppInfo app, Func<string?> workspaceId)`; `IReadOnlyList<PluginEntry> Plugins` (snapshot, replaced
  atomically); `event EventHandler? Changed` (raised after each reload, outside any lock); `Task ReloadAsync(CancellationToken ct)`
  (serialised: a reload requested while one runs waits for it and runs once more); `PluginEntry? Find(string pluginId)` (the loaded
  entry: the one that is not `Conflict`); `bool TrustWorkspace` (set by the CLI, M9-53).
- State rules, in order:
  1. `Invalid`: the folder has problems, or the manifest has errors (not `IsIncompatible`), or the folder name differs from the
     manifest id ("The folder name must be the plugin id {0}."), or `runtime.entry` is not in the package ("The entry script {0} is
     missing."). `Reason` = the first problem.
  2. `Incompatible`: `IsIncompatible`, or `YaapicRange` excludes `app.Version` ("Needs Yaapic {0}; this is {1}.").
  3. `Conflict`: a workspace entry whose id is also a valid user entry ("Also installed for you; your copy is used.").
  4. `NeedsReview`: no approval for `StateKey`, or approval hash differs from `ContentHash` ("Changed since you approved it."), or
     `NewHosts` is not empty ("Asks for new network hosts."). Without approval: "Not approved yet.". With `TrustWorkspace` a workspace
     entry is treated as approved with its declared hosts and enabled (nothing saved).
  5. `Disabled`: approval with `Enabled = false`.
  6. `Enabled`.
- A workspace entry needs `workspaceId()`; when it returns null, workspace entries are `NeedsReview` with "Open the workspace to
  approve its plugins." (the store lists none without a workspace anyway).
- Strings (EN and FR) for every reason above.

## Out of scope

Installing, approving, toggling (M9-49), contributions (M9-43), UI.

## Acceptance criteria

- [x] Tests in `Yaapic.Core.Tests/Plugins/PluginCatalogTests.cs` with the in-memory stores and a fixed `IAppInfo`: one test per state
  and reason; rule order (an invalid plugin that is also unapproved is `Invalid`); a user and a workspace copy of the same id ->
  user loaded, workspace `Conflict`, `Find` returns the user one; a changed file after approval -> `NeedsReview`; a new declared host
  -> `NeedsReview` with `NewHosts`; `TrustWorkspace`; `Changed` raised once per reload; two concurrent `ReloadAsync` calls end with
  the latest data.
- [x] Strings in both language files; architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(core): add the plugin catalog`
