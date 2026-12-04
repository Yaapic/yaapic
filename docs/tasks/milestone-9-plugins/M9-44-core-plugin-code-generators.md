# M9-44: Core: plugin code generators

Status: todo
Platform: any
Depends on: M9-43

## Goal

A plugin code generator appears next to the built-in targets in the code generation view and produces its text through the plugin
runtime (ADR 0033, "Extension points").

## Design decisions

- Read first: ADRs 0033 and 0034 ("Limits": 2 s, no network), M9-40, M9-43, `src/Yaapic.Core/CodeGeneration/ICodeGenerator.cs`,
  `CodeRequest.cs`, `CodeBody.cs`, `CodeRequestFactory`, `src/Yaapic.ViewModels/Requests/CodeGenerationViewModel.cs`.
- Input JSON (apiVersion 1), from `CodeRequest`:
  `{ "method": "GET", "url": "...", "headers": [{ "name", "value" }], "body": <body>, "authNote": "..." | null }` with `<body>`:
  `{ "kind": "none" }`, `{ "kind": "text", "contentType": "..." | null, "text": "..." }`, `{ "kind": "form", "fields": [{ "name",
  "value" }] }`, `{ "kind": "multipart", "parts": [{ "name", "value": "..." | null, "filePath": "..." | null }] }`,
  `{ "kind": "file", "path": "...", "contentType": "..." | null }`. Source-generated DTOs in `PluginJsonContext`.
- Output: a JSON string. Anything else -> failure "The plugin must return a string.".
- `src/Yaapic.Core/Plugins/Adapters/PluginCodeGenerator.cs` (`ICodeGenerator`): `Id` = `plugin:<pluginId>/<id>`, `DisplayName` =
  `<name> (<plugin name>)`, `EditorLanguage` from the manifest; `Generate` blocks on `PluginCallRunner.RunAsync(...,
  PluginCallKind.CodeGenerator, ...)` and returns the text with a trailing newline added when missing. On failure it returns a comment
  block `// The plugin {0} failed: {1}` (`#` instead of `//` when the editor language is `shell`, `powershell`, `python`, `ruby` or
  `yaml`), never throws.
- `PluginContributions` creates one adapter per `codeGenerators` entry of each `Enabled` plugin.
- `CodeGenerationViewModel` calls `Generate` through `Task.Run` (all generators, so the UI never blocks on a plugin), cancels the
  previous pending generation when the request or the target changes, and ignores stale results.
- The built-in generators' note for plugin auth (ADR 0033, "Authentication plugins in requests") is added in M9-47, not here.

## Out of scope

Importers and exporters (M9-45), UI changes (none: the target picker already lists `All`).

## Acceptance criteria

- [ ] Tests with `FakePluginRuntime`: the input JSON for each body kind (exact text); the adapter's id, display name and language;
  a string result with and without trailing newline; a non-string result and a failure give the comment block with the right comment
  marker; the registry lists the plugin target after the built-ins; the view model generates off the UI thread and drops a stale
  result (two quick target changes).
- [ ] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(core): add plugin code generators`
