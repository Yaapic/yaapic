# M9-52: ViewModel and composition: Plugins section, palette and wiring

Status: todo
Platform: any
Depends on: M9-41, M9-42, M9-44, M9-45, M9-47, M9-48, M9-50, M9-51

## Goal

The shell can show the Plugins section, the palette reaches it, and both apps build the whole plugin stack at start-up, so plugin
contributions work end to end once the views exist (ADR 0033, "Manager view", "Lifecycle").

## Design decisions

- Read first: ADRs 0023 and 0033, M6-76 (how sections were added), `src/Yaapic.ViewModels/Shell/ShellSection.cs`,
  `ShellViewModel.cs`, `ShellViewModel.Automation.cs`, `src/Yaapic.ViewModels/Palette/CommandsPaletteSource.cs`,
  `src/Yaapic.Composition/AppComposition.cs`, `HeadlessComposition.cs`.
- `ShellSection.Plugins` appended after the existing members (and after any member another milestone 9 track added first);
  `ShellViewModel`: `IsPluginsSection` (with `[NotifyPropertyChangedFor]` on `_section`), `Plugins` (`PluginsViewModel?`),
  `AttachPlugins(PluginsViewModel plugins)`, `ShowPluginsCommand` (can execute when attached). Like the tools: showing a tab returns
  to `Requests`; Ctrl+W and Ctrl+S do nothing while it is shown; the section is not saved; closing Yaapic is not affected (plugin
  calls are short and bounded).
- Palette (`CommandsPaletteSource`): `plugins` "Plugins" (shows the section) and `plugins-install` "Install plugin from file..."
  (shows the section, then runs `InstallCommand`). Hidden when not attached.
- `AppComposition.CreateShell` (both apps; one change, shared):
  - `FilePluginFolderStore(workspaceRoot, userDataDirectory)`, `FilePluginStateStore(userDataDirectory)`,
    `ZipPluginPackageReader`, `PluginManifestParser(new VYaml tree reader used by import)`, `PluginCatalog(..., app info,
    () => workspace id)`;
  - `PluginRuntime` (Scripting), a dedicated `IHttpTransport` instance for plugins built like the main one but **without** the client
    certificate provider and without cookie handling (ADR 0034), `PluginCallRunner(runtime, pluginTransport, redactor, time,
    console sink -> ConsoleViewModel with the origin)`;
  - `PluginContributions(catalog, calls)` passed to `CodeGeneratorRegistry`, `ImporterRegistry`, `ExporterRegistry`; a
    `PluginAuthMethod` passed to `RequestAuthenticator.CreateDefault` (so the Runner, monitors and load tests get it through the
    shared authenticator); `PluginSnippetSync` started;
  - `PluginManager`, `PluginsViewModel`, `shell.AttachPlugins(...)`;
  - after the workspace loads: `catalog.ReloadAsync` fire-and-forget with failures written to the console as `warn` "Plugins could not
    be loaded: {0}" (start-up never fails because of plugins).
- `HeadlessComposition` gets the same Core stack without view models (used by M9-53); it does not reload by itself.

## Out of scope

The views (M9-54 to M9-57), CLI options (M9-53).

## Acceptance criteria

- [ ] `Yaapic.ViewModels.Tests`: default section unchanged; not attached -> `ShowPluginsCommand` cannot execute and the palette entries
  are hidden; attached -> the command sets `Plugins` and the bools; showing a tab returns to `Requests`; Ctrl+W/Ctrl+S no-ops while
  shown; both palette entries.
- [ ] A composition test (as the existing ones) builds the shell over a temporary workspace with one valid, approved user plugin
  (written by the test, with `plugins.json`): its code generator is in `CodeGeneratorRegistry.All`, its auth method in the
  authenticator, and a plugin that fails to parse only produces a console warning.
- [ ] Localization tests green; architecture tests green; 0 warnings, XML docs, all tests green; both apps build and start (nothing
  visible yet besides the palette entries).

## Suggested commit message

`feat(composition): wire plugins and the Plugins section`
