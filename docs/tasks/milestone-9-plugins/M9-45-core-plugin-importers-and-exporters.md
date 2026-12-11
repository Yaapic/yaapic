# M9-45: Core: plugin importers and exporters

Status: done
Platform: any
Depends on: M9-43

## Goal

Plugin importers and exporters appear in the import and export dialogs and exchange collections with the plugin in one shared JSON
shape (ADR 0033, "Extension points").

## Design decisions

- Read first: ADRs 0016 and 0017 (what the built-in importers and exporters map and report), ADRs 0033 and 0034 ("Limits": sniff 1 s,
  import and export 15 s, 128 MiB, 20 MiB results, no network), M9-43, `src/Yaapic.Core/Import/` (`IImporter`, `ImportInput`,
  `ImportBundle`, `ImportContext`, `ImportReport`, `ImportException`), `src/Yaapic.Core/Export/` (`IExporter`, `ExportSource`,
  `ExportResult`, `ExportException`), `src/Yaapic.ViewModels/Import/ImportViewModel.cs`, `ExportViewModel.cs`.
- **Plugin collection JSON** (apiVersion 1), `src/Yaapic.Core/Plugins/Adapters/PluginCollectionJson.cs` (DTOs in `PluginJsonContext`)
  plus a mapper to and from Yaapic types:
  ```
  { "name": "...", "variables": [Var], "items": [Item], "environments": [{ "name": "...", "variables": [Var] }],
    "globals": [Var], "warnings": ["..."] }
  Var  = { "name", "value", "enabled": true }
  Item = { "type": "folder", "name", "variables": [Var], "items": [Item] }
       | { "type": "request", "name", "method", "url", "headers": [Var], "body": Body, "auth": Auth,
           "scripts": { "preRequest": Script | null, "postResponse": Script | null } }
  Body = { "kind": "none" } | { "kind": "raw", "contentType", "text" } | { "kind": "urlencoded", "fields": [Var] }
       | { "kind": "formdata", "fields": [{ "name", "value", "enabled", "isFile": false }] }
  Auth = { "kind": "none" } | { "kind": "basic", "username", "password" } | { "kind": "bearer", "token" }
       | { "kind": "apikey", "key", "value", "in": "header" | "query" }
  Script = { "language": "javascript" | "lua", "source" }
  ```
  `globals` and `warnings` are ignored on import except that each warning becomes an import report warning prefixed with the plugin
  name. Missing optional keys take defaults (`enabled` true, empty lists, auth none, body none).
- **Import** (`PluginImporter : IImporter`, id `plugin:<pluginId>/<id>`, display name `<name> (<plugin name>)`): input
  `{ "name": "...", "files": [{ "path": "...", "text": "..." }] }` from `ImportInput`. `Sniff` calls the `sniff` function (absent ->
  `None`; result `"none"`, `"possible"`, `"certain"`; anything else or a failure -> `None`). `Import` calls `function`, maps the result
  into an `ImportBundle` with the same report conventions as the built-in importers: unknown body or auth kinds -> default plus one
  warning "Unsupported {0} in {1} was replaced by none."; an invalid method -> GET plus a warning; a failure -> `ImportException`
  "The plugin {0} failed: {1}". Secret flags are never set by plugins.
- **Export** (`PluginExporter : IExporter`): input = the `ExportSource` mapped to the collection JSON (secret values already blank,
  ADR 0016); protocol requests skipped with the M7-10 report warning; OAuth 2.0, JWT, Digest, AWS and plugin auth exported as
  `{ "kind": "none" }` with one warning per request "Authentication {0} of {1} is not exported."; binary bodies as none with a
  warning; request settings are not exported. Output `{ "files": [{ "name": "...", "text": "..." }], "warnings": ["..."] }`:
  file names must pass `PluginPackageRules.IsSafePath` and have no `/` ("The plugin returned an unsafe file name: {0}."), at least one
  file; mapped to `ExportResult` (UTF-8). Failure -> `ExportException` "The plugin {0} failed: {1}".
- `ImportViewModel` and `ExportViewModel` run the import and export off the UI thread (`Task.Run`) if they do not already, and show
  the busy state they use today.

## Out of scope

Plugin auth on import (a plugin cannot produce `AuthKind.Plugin` in v1), environments-only import from plugins beyond the shape above.

## Acceptance criteria

- [x] Tests with `FakePluginRuntime`: collection JSON round trip for every body and auth kind, folders, variables, scripts; import report
  warnings (plugin warnings, unsupported kinds, bad method); sniff mapping including garbage and failure; export input for a collection
  with a secret row (blank value), a gRPC request (skipped), an OAuth 2.0 request (none plus warning); export output with two files,
  an unsafe name, no file; failures become the right exceptions.
- [x] Both dialogs list plugin formats after the built-ins (view model tests) and stay responsive during a slow fake call.
- [x] Strings in both language files; architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(core): add plugin importers and exporters`
