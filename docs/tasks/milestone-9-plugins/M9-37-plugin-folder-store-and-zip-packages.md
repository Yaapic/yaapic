# M9-37: Core and Infrastructure: plugin folder store and ZIP packages

Status: done
Platform: any
Depends on: M9-35, M9-36

## Goal

Read plugin folders from the user and workspace locations, install and remove them atomically, and read and write `.yaapic-plugin`
ZIP packages with the ADR 0034 checks (ADR 0033, "Where plugins live", "Packaging").

## Design decisions

- Read first: ADRs 0033 and 0034, M9-35, M9-36, `src/Yaapic.Infrastructure/Storage/Workspace.cs`, `FileMockServerStore.cs` (atomic
  writes in the workspace).
- Core, `src/Yaapic.Core/Plugins/Storage/`:
  - `PluginFolder(PluginLocation Location, string Name, string Path, PluginPackage? Package, IReadOnlyList<string> Problems)`:
    `Package` is null when the folder breaks the rules (then `Problems` says why).
  - `IPluginFolderStore`: `bool HasWorkspace`; `Task<IReadOnlyList<PluginFolder>> ListAsync(CancellationToken ct)` (user folders
    then workspace folders, each sorted by name); `Task InstallAsync(PluginLocation location, string pluginId, PluginPackage
    package, CancellationToken ct)`; `Task RemoveAsync(PluginLocation location, string pluginId, CancellationToken ct)`;
    `string PathOf(PluginLocation location, string pluginId)`.
  - `IPluginPackageReader`: `Task<PluginPackage> ReadAsync(string path, CancellationToken ct)` (throws `PluginPackageException`).
  - `IPluginPackageWriter`: `Task WriteAsync(PluginPackage package, string path, CancellationToken ct)`.
  - `InMemoryPluginFolderStore` in `tests/Yaapic.TestDoubles/`.
- Infrastructure, `src/Yaapic.Infrastructure/Plugins/`:
  - `FilePluginFolderStore(string? workspaceRoot, string? userDataDirectory = null)`: user root `<user data dir>/Yaapic/plugins`,
    workspace root `<workspace>/plugins` (neither is created until an install). `ListAsync` skips names starting with `.` and
    directories that are reparse points (symbolic links, junctions); inside a plugin folder a reparse point anywhere gives the problem
    "Symbolic links are not allowed in a plugin."; files are read only after `PluginPackageRules.Check` passes on the listed paths and
    sizes, so an oversized folder is never loaded into memory.
  - `InstallAsync`: writes every file into `plugins/.<id>.tmp-<guid>/` (paths checked again with `IsSafePath`, the full path must stay
    under the temporary folder), then moves an existing `plugins/<id>/` to `plugins/.<id>.old-<guid>/`, moves the temporary folder to
    `plugins/<id>/`, deletes the old one; on any failure deletes the temporary folder and moves the old one back. `RemoveAsync`
    deletes `plugins/<id>/` (missing folder: no error).
  - `ZipPluginPackageReader`: `ZipArchive` read mode; refuses more than 200 entries before reading any; per entry: path rules,
    symlink when `(ExternalAttributes >> 16) & 0xF000 == 0xA000` ("Symbolic links are not allowed in a plugin."), directory entries
    skipped, ratio `Length / max(CompressedLength, 1)` over 100 ("{0} is compressed suspiciously well."); inflates through a counting
    stream that stops at the per-file and total limits whatever the header says; a non-ZIP or corrupt file -> "This file is not a
    plugin package."; then `PluginPackageRules.Check`.
  - `ZipPluginPackageWriter`: entries in ordinal path order, `CompressionLevel.Optimal`, every `LastWriteTime` =
    `2000-01-01T00:00:00Z`, no directory entries, no extra attributes; written to a temp file then moved.

## Out of scope

Validation of the manifest (M9-34), states (M9-38), UI.

## Acceptance criteria

- [x] Infrastructure tests in temporary directories: list both locations with the order above; a `.hidden` folder skipped; a symlinked
  folder skipped and a symlink inside a plugin reported (skipped on Windows when symlinks cannot be created); an oversized folder
  reported without reading its files; install new, install over an existing version, install failure in the middle restores the old
  folder (simulate with a read-only file or an injected failure seam), remove.
- [x] ZIP tests with archives built in the test: valid package; zip slip (`../evil.js`), absolute path, backslash, symlink entry, 201
  entries, an entry whose header lies about its size (inflates past 5 MiB), ratio over 100, not a ZIP; writer output is byte-identical
  for the same package written twice and reads back equal.
- [x] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(infra): add the plugin folder store and ZIP packages`
