# M7-31: Core: `.proto` imports and well-known types

Status: done
Platform: any
Depends on: M7-30

## Goal

Load a set of `.proto` files with their imports through a port and build the resolved schema, with the well-known types embedded
(ADR 0027, "Schema sources", "Well-known types").

## Design decisions

- Read first: ADR 0027; M7-28 (`ProtoSchema.Build`), M7-30 (`ProtoParser`); the `google/protobuf/*.proto` sources of the protobuf
  repository (BSD-3-Clause).
- `src/Yaapic.Core/Grpc/Proto/`:
  - `IProtoSourceReader`: `Task<ProtoSource?> ReadAsync(string path, IReadOnlyList<string> searchDirectories, CancellationToken ct)`
    returns `ProtoSource(string ResolvedPath, string Text)` or null when not found (implemented in M7-40).
  - `WellKnownProtos` (static): `bool TryGet(string importPath, out string text)` for `google/protobuf/any.proto`, `duration.proto`,
    `empty.proto`, `field_mask.proto`, `struct.proto`, `timestamp.proto`, `wrappers.proto`; the texts are `const string`s copied from the
    protobuf repository with their license header kept (comments may be trimmed), and the copyright notice added to `docs/dependencies.md`.
  - `ProtoSchemaLoader`, constructor `(IProtoSourceReader reader)`: `Task<ProtoLoadResult> LoadAsync(IReadOnlyList<string> files,
    IReadOnlyList<string> importPaths, CancellationToken ct)` -> `ProtoLoadResult(ProtoSchema? Schema, IReadOnlyList<string> Errors,
    IReadOnlyList<string> Warnings)`. For each root file: read it (search directories: none, the path is used as given), parse, then for
    each import: well-known first, else read with the search directories = the folder of the importing file, then `importPaths` in order.
    Each file is parsed once (keyed by resolved path; the import name is the `ProtoFileDef.Name`); an import cycle is an error
    "Import cycle: a.proto -> b.proto -> a.proto"; a missing import is an error "Import not found: {0} (imported by {1})"; parse errors are
    collected (the `ProtoParseException` message). At most 500 files. Then `ProtoSchema.Build` over every loaded file.
- No file access in Core: tests use an in-memory reader (`InMemoryProtoSourceReader` in `Yaapic.TestDoubles`).

## Out of scope

The disk reader (M7-40), reflection (M7-38).

## Acceptance criteria

- [x] Tests in `Yaapic.Core.Tests/Grpc/Proto/`: a two-file schema with a relative import; import found through an import path; a message
  using `google.protobuf.Timestamp` and `Empty` resolves; missing import; cycle; a parse error reported with its position; a file imported
  twice parsed once; each embedded well-known file parses without error.
- [x] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(core): load proto files with imports and well-known types`
