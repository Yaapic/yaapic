# M9-06: Infrastructure: flow file store

Status: done
Platform: any
Depends on: M9-04

## Goal

Persist flows as `flows/<slug>.flow.yaml` files in the workspace (ADR 0031, "File format").

## Design decisions

- Read first: ADR 0031; M6-28 (the same card for mock servers); `docs/file-format.md`; `src/Yaapic.Core/Storage/IMockServerStore.cs`
  and `IMonitorStore.cs`; in `src/Yaapic.Infrastructure/Storage/`: `FileMockServerStore.cs`, `MockServerFileDto.cs`,
  `MockServerYamlSerializer.cs`, `KeyValueMapper.cs`, `WorkspaceFiles.cs`, and the way request scripts are written as literal blocks;
  `tests/Yaapic.TestDoubles/InMemoryMockServerStore.cs`.
- Port `src/Yaapic.Core/Storage/IFlowStore.cs`: `Task<FlowListing> ListAsync(CancellationToken ct)` where
  `FlowListing(IReadOnlyList<FlowDefinition> Flows, IReadOnlyList<string> Warnings)` (flows sorted by name, ordinal ignoring case, then
  id; one warning per unreadable file and per skipped node), `Task SaveAsync(FlowDefinition flow, CancellationToken ct)` (create or
  replace by id; a rename moves the file), `Task DeleteAsync(Guid id, CancellationToken ct)` (unknown id: no-op). All throw
  `StorageException` on I/O errors. If the mock and monitor stores report listing errors another way, follow them instead and say so in
  Notes.
- `src/Yaapic.Infrastructure/Storage/FlowFileDto.cs` (`[YamlObject]`): `FlowFileDto` (`version`, `id`, `name`, `variables`, `nodes`,
  `edges`), `FlowNodeFileDto` (`id`, `kind`, `name`, `x`, `y`, then optional `request`, `script` (`FlowScriptFileDto`: `language`,
  `source`), `match`, `checks`, `forEach` (`FlowForEachFileDto`: `source`, `name`, `itemVariable`, `maxItems`), `delayMs`,
  `assignments`), `FlowCheckFileDto` (`source`, `name`, `operator`, `value`, `enabled`, `label`), `FlowAssignmentFileDto` (`variable`,
  `source`, `name`), `FlowEdgeFileDto` (`id`, `from`, `port`, `to`).
- `FlowYamlSerializer`: writes the keys in the order of ADR 0031; per-kind keys only for their kind (`match` and `checks` for condition,
  `checks` only for assert); `x`/`y` written as integers when whole; script source as a literal block; `language` as the script files
  do (`javascript`, `lua`). Reads: a missing or different `version` is an error for the file; a node with an unknown `kind` is skipped
  with the warning "{file}: node '{name}' has an unknown kind '{kind}' and was skipped."; edges pointing at a skipped node are dropped
  silently (the validator would flag them otherwise).
- `FileFlowStore`: folder `flows/`, file `<slug>.flow.yaml`, slug fallback `flow`, collisions and atomic writes as `FileMockServerStore`.
- `tests/Yaapic.TestDoubles/InMemoryFlowStore.cs` (same contract).
- `docs/file-format.md`: the layout gains `flows/<slug>.flow.yaml    one flow per file`, and a "Flow file" section (decision record ADR
  0031, keys, per-kind keys, the example of the ADR, "no secrets in flow files").

## Out of scope

Running flows, the view model.

## Acceptance criteria

- [x] Tests in `Yaapic.Infrastructure.Tests` on a temporary workspace: save, list, round trip of every node kind and every field
  (multi-line JavaScript and Lua scripts, checks with labels, disabled check, assignments, for-each, fractional and whole positions), the
  YAML text of the ADR example matches an expected literal, rename moves the file, delete, two flows with the same name get distinct
  files, a corrupt file and a wrong version are skipped with a warning, an unknown kind is skipped with its warning and its edges
  dropped.
- [x] `InMemoryFlowStore` tests (or the shared contract tests if the project has them).
- [x] Architecture tests green, 0 warnings, XML docs, all tests green; no IL2xxx/IL3xxx in the build.

## Notes

Listing errors are returned in `FlowListing.Warnings` as the card says (the mock and monitor stores expose `LastListErrors` instead).

## Suggested commit message

`feat(infrastructure): store flows in the workspace`
