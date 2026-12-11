# M9-34: Core: plugin manifest model, parser and validation

Status: done
Platform: any
Depends on: M9-30, M9-33

## Goal

Read `plugin.yaml` into a typed manifest and report every problem, so the catalog, the installer and `yaapic-cli plugin validate`
share one set of rules (ADR 0033, "Manifest").

## Design decisions

- Read first: ADR 0033 ("Manifest", "Extension points"), ADR 0034 ("Permissions"), `src/Yaapic.Core/Import/IYamlTreeReader.cs` and
  `DataNode` (the YAML tree), `src/Yaapic.Core/Updates/AppVersion.cs` (SemVer parsing and precedence, reused for plugin versions),
  M9-33, `src/Yaapic.UI.Abstractions/Editing/ScriptSnippetCatalogue.cs` (`ScriptSnippetPhase` names).
- `src/Yaapic.Core/Plugins/Manifest/`:
  - `VersionRange` (sealed record): `static bool TryParse(string text, out VersionRange? range, out string? error)`; comparators
    `>=`, `>`, `<=`, `<`, `=` followed by an `AppVersion`, separated by spaces, at least one; `bool Includes(AppVersion version)`
    (all comparators hold, SemVer precedence); `ToString()` gives the normalised text.
  - `PluginManifest` (sealed record): `int ApiVersion`, `string Id`, `string Name`, `AppVersion Version`, `string Publisher`,
    `string Description`, `string? Homepage`, `string? License`, `VersionRange YaapicRange`, `PluginRuntimeSpec? Runtime`,
    `IReadOnlyList<HostPattern> Network`, `ManifestContributions Contributes`.
  - `PluginRuntimeSpec(ScriptLanguage Language, string Entry)`.
  - `ManifestContributions(IReadOnlyList<CodeGeneratorContribution>
    CodeGenerators, IReadOnlyList<ImporterContribution> Importers, IReadOnlyList<ExporterContribution> Exporters,
    IReadOnlyList<AuthMethodContribution> AuthMethods, IReadOnlyList<SnippetContribution> Snippets)`; `bool HasScripted`.
  - `CodeGeneratorContribution(string Id, string Name, string EditorLanguage, string Function)`;
    `ImporterContribution(string Id, string Name, string? Sniff, string Function)`;
    `ExporterContribution(string Id, string Name, string FileExtension, bool RequiresCollection, string Function)`;
    `AuthMethodContribution(string Id, string Name, string Function, IReadOnlyList<PluginAuthField> Fields)`;
    `PluginAuthField(string Name, string Label, PluginFieldKind Kind, string Default, IReadOnlyList<string> Choices)`;
    `PluginFieldKind` enum: `Text`, `Secret`, `Multiline`, `Choice`;
    `SnippetContribution(string Prefix, string Name, string Phase, string? JavaScript, string? Lua)` (`Phase` is `any`,
    `preRequest` or `postResponse`; Core does not reference UI.Abstractions).
  - `static string GlobalId(string pluginId, string contributionId)` -> `plugin:<pluginId>/<contributionId>` (on `PluginManifest`).
  - `PluginManifestParser(IYamlTreeReader yaml)`: `PluginManifestResult Parse(string text)`;
    `PluginManifestResult(PluginManifest? Manifest, IReadOnlyList<string> Errors, IReadOnlyList<string> Warnings,
    bool IsIncompatible)`; `Manifest` is null when `Errors` is not empty. `IsIncompatible` is true (with the message in `Errors`) when
    `apiVersion` is not 1 ("This plugin needs plugin API version {0}; this Yaapic supports 1.") — the catalog uses it for
    `Incompatible` instead of `Invalid`. Checking `engines.yaapic` against the running version is the catalog's job (M9-38).
- Rules and messages (EN and FR strings; `{0}` is the key path such as `contributes.authMethods[1].id`): text over 64 KiB ->
  "plugin.yaml is larger than 64 KiB."; YAML error -> "plugin.yaml is not valid YAML: {0}" (the reader's message with line and
  column); missing required key (`apiVersion`, `id`, `name`, `version`, `publisher`, `engines.yaapic`) -> "Missing {0}."; `id`
  pattern and length; `name` 1..60; `version` must parse; `description` <= 300; `homepage` must be an absolute `https` URL; `license`
  <= 60; range must parse; `runtime` required when any scripted contribution exists ("runtime is required for code generators,
  importers, exporters and authentication methods.") and forbidden otherwise; `runtime.language` `javascript` or `lua`;
  `runtime.kind: process` -> "Process plugins are not supported in this version of Yaapic."; `runtime.entry` a relative path
  ending in `.js` (javascript) or `.lua` (lua); contribution id pattern and uniqueness per kind; function names; counts (20 per
  kind, 20 fields, 100 snippets); field `name` matches `^[A-Za-z][A-Za-z0-9_]{0,39}$` and is unique; `choice` needs 1..20 `choices`
  and its `default` must be one of them; snippets need `prefix` (`^[a-z][a-z0-9]{1,29}$`), `name`, a valid `phase` (default `any`)
  and at least one of `javascript`, `lua`; `exporters[].fileExtension` starts with `.`; `permissions.network` patterns through
  `HostPattern.TryParse` (its errors), at most 20; any other key under `permissions` -> "Unknown permission: {0}."; any other
  unknown key -> warning "Unknown key {0} is ignored.".
- The parser never throws for content; it throws only `ArgumentNullException`.

## Out of scope

Reading files (M9-37), package rules (M9-35), states (M9-38).

## Acceptance criteria

- [x] Tests in `Yaapic.Core.Tests/Plugins/PluginManifestParserTests.cs` with the real YAML reader from Infrastructure (or the test
  double the import tests use): the ADR 0033 example parses with every field; one test per rule and message; `apiVersion: 2` gives
  `IsIncompatible`; several errors are all reported; unknown keys give warnings only; `GlobalId`.
- [x] `VersionRangeTests`: each comparator, combinations, pre-release precedence (`1.0.0-beta < 1.0.0`), parse errors.
- [x] Strings in both language files; architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(core): add the plugin manifest parser`
