# M9-36: Core and Infrastructure: plugin state store

Status: todo
Platform: any
Depends on: M9-31

## Goal

Persist, per user and outside every workspace, which plugin versions the user approved, with which content hash and granted hosts,
and whether each is enabled (ADR 0034, "Trust and consent").

## Design decisions

- Read first: ADR 0034, `src/Yaapic.Infrastructure/Preferences/FilePreferencesStore.cs` and
  `src/Yaapic.Infrastructure/Updates/FileUpdateSettingsStore.cs` (per-user JSON files, user data directory, source-generated JSON,
  atomic write), `src/Yaapic.Infrastructure/Secrets/DefaultVaultLocation.cs`.
- `src/Yaapic.Core/Plugins/State/`:
  - `PluginLocation` enum: `User`, `Workspace`.
  - `PluginStateKey` (static): `string For(PluginLocation location, string pluginId, string? workspaceId)` -> `user/<id>` or
    `workspace/<workspaceId>/<id>` (throws `ArgumentException` for `Workspace` without a workspace id).
  - `PluginApproval(string Key, string Version, string ContentHash, IReadOnlyList<string> GrantedNetwork, bool Enabled,
    DateTimeOffset ApprovedAt)` (sealed record).
  - `IPluginStateStore`: `Task<IReadOnlyList<PluginApproval>> LoadAsync(CancellationToken ct)` (missing or unreadable file -> empty
    list, never throws for those: an unreadable file means "nothing approved", the safe default) and
    `Task SaveAsync(IReadOnlyList<PluginApproval> approvals, CancellationToken ct)` (throws `StorageException` when it cannot write).
  - `InMemoryPluginStateStore` in `tests/Yaapic.TestDoubles/`.
- `src/Yaapic.Infrastructure/Plugins/FilePluginStateStore.cs`: constructor `(string? userDataDirectory = null)`; file
  `<user data dir>/Yaapic/plugins.json`: `{ "version": 1, "plugins": [ { "key", "version", "contentHash", "grantedNetwork": [],
  "enabled", "approvedAt" } ] }`, written atomically (temp file then move), UTF-8, indented, entries sorted by key; file mode 0600
  on Unix like the vault. A different `version` reads as empty. Source-generated `JsonSerializerContext`.

## Out of scope

Deciding states (M9-38), the manager (M9-49).

## Acceptance criteria

- [ ] Core tests: `PluginStateKey` for both locations and the exception.
- [ ] Infrastructure tests in a temporary directory: round trip; missing file -> empty; corrupt JSON -> empty; other `version` ->
  empty; entries written sorted by key; the temp file is gone after a save; on Unix the mode is 0600 (skipped on Windows).
- [ ] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(plugins): add the plugin state store`
