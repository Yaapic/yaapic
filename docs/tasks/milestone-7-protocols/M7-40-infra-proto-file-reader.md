# M7-40: Infrastructure: `.proto` file reader

Status: done
Platform: any
Depends on: M7-31

## Goal

`IProtoSourceReader` over the file system, with paths relative to the workspace (ADR 0027, "Schema sources").

## Design decisions

- Read first: ADR 0027; M7-31 (port and how the loader calls it); `src/Yaapic.Infrastructure/Storage/Workspace.cs` (workspace root).
- `src/Yaapic.Infrastructure/Grpc/FileProtoSourceReader.cs`, constructor `(string workspaceRoot)`:
  `ReadAsync(path, searchDirectories, ct)`:
  - With no search directories: `path` absolute is used as is; relative resolves against `workspaceRoot`.
  - With search directories: each directory (relative ones resolved against `workspaceRoot`) combined with `path` (forward slashes
    normalized), first existing file wins.
  - Files over 4 MiB throw `IOException("{0} is larger than 4 MiB")`; `ProtoSchemaLoader` (M7-31) is updated here to catch `IOException`
    and report its message as an error.
  - Read as UTF-8 (BOM removed); `ResolvedPath` is the full path. Missing files return null.

## Out of scope

Watching files for changes (the user presses Reload).

## Acceptance criteria

- [x] Tests in `Yaapic.Infrastructure.Tests/Grpc/` on a temporary folder: relative and absolute root files; import found in the importing
  file's folder and in an import path; first search directory wins; missing file null; a 5 MiB file reported as an error through
  `ProtoSchemaLoader`; BOM removed.
- [x] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(infrastructure): read proto files from the workspace`
