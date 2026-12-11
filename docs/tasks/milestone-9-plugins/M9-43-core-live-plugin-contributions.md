# M9-43: Core: live plugin contributions in the registries

Status: done
Platform: any
Depends on: M9-38, M9-40

## Goal

The code generator, importer and exporter registries and the snippet list read the contributions of the currently `Enabled` plugins,
so enabling, disabling, installing or removing a plugin takes effect at once (ADR 0033, "Lifecycle", "Extension points").

## Design decisions

- Read first: ADR 0033, M9-38, `src/Yaapic.Core/CodeGeneration/CodeGeneratorRegistry.cs`, `src/Yaapic.Core/Import/ImporterRegistry.cs`,
  `src/Yaapic.Core/Export/ExporterRegistry.cs`, their callers in `Yaapic.ViewModels` (`CodeGenerationViewModel`, `ImportViewModel`,
  `ExportViewModel`) and `AppComposition`.
- `src/Yaapic.Core/Plugins/IPluginContributions.cs`: `IReadOnlyList<ICodeGenerator> CodeGenerators`, `IReadOnlyList<IImporter>
  Importers`, `IReadOnlyList<IExporter> Exporters`, `IReadOnlyList<PluginSnippet> Snippets`, `AuthMethodContribution?
  FindAuthMethod(string pluginId, string methodId, out PluginEntry? plugin)`, `IReadOnlyList<PluginAuthChoice> AuthMethods`,
  `event EventHandler? Changed`. `PluginSnippet(string PluginName, SnippetContribution Snippet)`; `PluginAuthChoice(string PluginId,
  string PluginName, AuthMethodContribution Method)`.
- `src/Yaapic.Core/Plugins/PluginContributions.cs` (sealed class): constructor `(PluginCatalog catalog, PluginCallRunner calls)`;
  on `catalog.Changed` rebuilds every list from the `Enabled` entries in catalog order, swaps them atomically, then raises
  `Changed`. Adapter creation is a private method per kind: this card fills snippets and auth choices (plain data) and leaves code
  generators, importers and exporters empty; M9-44 and M9-45 add their adapters there.
- Registries (constructor gains an optional last parameter `IPluginContributions? plugins = null`, existing callers unchanged):
  - `CodeGeneratorRegistry.All` = built-ins then plugin generators; `Find(id)` searches both; `event EventHandler? Changed`
    forwarded from the contributions.
  - `ImporterRegistry.Importers` = built-ins then plugins; `Detect(input)` runs the built-in sniffs first and the plugin sniffs only
    when no built-in importer is `Certain`; `Changed`.
  - `ExporterRegistry.Exporters` = built-ins then plugins; `Changed`.
  - The lists are computed per read from the current snapshot (no caching beyond the contributions' own snapshot).
- `CodeGenerationViewModel`, `ImportViewModel` and `ExportViewModel` refresh their format/target lists on the registry `Changed`
  (marshalled to the UI context as the other view models do); a selected entry that disappears falls back to the first one.
- `PluginCallRunner` is constructed in this card's tests with `FakePluginRuntime` only.

## Out of scope

The adapters (M9-44, M9-45, M9-47), snippets in the editors (M9-48), composition (M9-52).

## Acceptance criteria

- [x] Tests: with no plugins every registry returns exactly its built-ins (existing registry tests unchanged); enabling a plugin with
  two snippets and one auth method fills `Snippets` and `AuthMethods` and raises `Changed` once; disabling empties them;
  `FindAuthMethod` finds only `Enabled` plugins; `Detect` skips plugin sniffs when a built-in is `Certain`; the three view models
  refresh their lists on `Changed` and fall back when the selection disappears.
- [x] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(core): read plugin contributions live in the registries`
