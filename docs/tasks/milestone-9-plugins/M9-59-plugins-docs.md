# M9-59: Plugins docs

Status: todo
Platform: any
Depends on: M9-54, M9-55, M9-56, M9-57, M9-58

## Goal

Users and plugin authors can find out what plugins are, how to install and trust them, and how to write one; the architecture and
format docs match what was built.

## Design decisions

- Read first: ADRs 0033 and 0034, M6-60 (the docs card pattern), the Notes of the M9 plugin cards, `docs/spikes/m9-plugins.md`.
- New `docs/plugins.md` (user and author level): what a plugin can and cannot do (the extension point table, what is not in v1);
  installing (for me, for a workspace), the states and what to do for each, the consent dialog and what approving means, network
  hosts, removing; writing a plugin: folder layout, the full manifest reference (every key, rule and limit), the plugin script API in
  JavaScript and Lua, the data shapes for each extension point (code request, plugin collection JSON, auth input and output), limits
  and errors, debugging with `console` and the console panel, `yaapic-cli plugin validate` and `pack`, a walk through the two samples;
  CI with `--trust-workspace-plugins`; troubleshooting (Needs review after `git pull`, Conflict, Incompatible, timeouts, denied
  host).
- `docs/architecture.md`: a "Plugins (milestone 9)" section with a small diagram in the existing style: `PluginCatalog` (folder store,
  state store, manifest parser) -> `PluginContributions` -> adapters (`PluginCodeGenerator`, `PluginImporter`, `PluginExporter`,
  `PluginAuthMethod`) -> registries; `PluginCallRunner` -> `IPluginRuntime` (`PluginRuntime` in Scripting) and `PluginHost` (network
  policy, transport); `PluginManager` and `PluginsViewModel`.
- `docs/file-format.md`: `plugin` auth type (check M9-46 wrote it), the `plugins/` workspace folder, `plugins.json` (per user, not in
  the workspace).
- `docs/scripting-compatibility.md`: a short "Plugin scripts" section that points to `plugins.md` and says the request-script API is
  not available there.
- `docs/dependencies.md`: Milestone 9 plugins: **no new package**.
- Root `README.md`: the feature list gains plugins.
- The milestone summary in `docs/tasks/README.md` is written by the milestone 9 docs card that closes the milestone, not here; add
  this track's delivered/deferred lines to it if that card is already done, else leave a Notes entry for it.

## Out of scope

Wiki pages (a later wiki card), screenshots.

## Acceptance criteria

- [ ] The documents above are updated and their relative links work (open each); every manifest key in `plugins.md` matches
  `PluginManifestParser`.
- [ ] Deferred items listed in `plugins.md`: signing, registry, process and WebAssembly plugins, themes, viewers, sidebar tools,
  request hooks, file-system watcher.
- [ ] No code changed; the build still has 0 warnings.

## Suggested commit message

`docs: document plugins`

## Notes

- Wiki pages written for the Windows views (branch `docs/wiki-plugins-and-ai`): `docs/wiki/Plugins.md`, plus cross-links in the Authentication,
  Code generation, Import and export, Scripting, Command-line runner and Troubleshooting pages. The card status stays `todo`: it also
  depends on the Avalonia cards.
- Still to do for the Avalonia docs: describe and check the macOS and Linux **Plugins** view and consent dialog, the per-user plugin folder
  and `plugins.json` location on those systems, and add screenshots (none were taken: the wiki page has no image). The wiki page states
  this in its "Platform notes" section. `docs/plugins.md` and the other documents of this card are not written by this note.
