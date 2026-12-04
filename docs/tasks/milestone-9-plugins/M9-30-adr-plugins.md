# M9-30: ADR 0033: plugins

Status: done
Platform: any
Depends on: none

## Goal

Write ADR 0033, the reference for how milestone 9 lets people extend Yaapic under Native AOT: what a plugin is, its manifest, the
extension points, where plugins live, their states, packaging, lifecycle, the manager view, plugin authentication in requests and the
command-line runner. Security (sandbox, permissions, trust, secrets, package checks) is ADR 0034 (M9-31). Docs only. The decisions
below are final and were written together with the cards, hence `done`.

## Design decisions (recorded in the ADR)

- **Options considered**: (1) .NET assemblies / MEF (impossible under Native AOT, reflection); (2) native libraries with a C ABI
  (no sandbox, per-RID builds, can crash Yaapic); (3) out-of-process stdio JSON-RPC (full user rights, per-OS binaries, process
  lifecycle; deferred, `runtime.kind: process` reserved and refused); (4) WebAssembly (new native dependency; deferred); (5) script
  plugins on the shipped QuickJS-NG and Lua engines plus declarative contributions (chosen).
- **Plugin** = a folder named after its id with `plugin.yaml` and at most one entry script; no `require`.
- **Manifest** keys: `apiVersion` (1), `id` (reverse-DNS), `name`, `version` (SemVer, `AppVersion` rules), `publisher`,
  `description`, `homepage`, `license`, `engines.yaapic` (comparator range), `runtime` (`language`, `entry`), `permissions`
  (`network`), `contributes` (`codeGenerators`, `importers`, `exporters`, `authMethods`, `snippets`). Global contribution id
  `plugin:<pluginId>/<contributionId>`.
- **Extension points v1**: code generators (`ICodeGenerator`), importers (`IImporter`), exporters (`IExporter`), auth methods
  (`IAuthMethod` for `AuthKind.Plugin`), snippets (declarative). Not in v1: themes, viewers, sidebar tools, request hooks, protocols,
  process and WebAssembly plugins, a registry.
- **Plugin script API**: fresh runtime per call, a plugin prelude (`yaapic.plugin`, `console`, `yaapic.crypto`, `yaapic.base64`,
  `yaapic.uuid`, `yaapic.time.now`, Lua `yaapic.json`, `yaapic.http.send` for auth methods only), named global function called with
  one JSON argument.
- **Locations**: `<user data dir>/Yaapic/plugins/<id>/` and `<workspace>/plugins/<id>/`; user copy wins, workspace copy `Conflict`;
  state in `<user data dir>/Yaapic/plugins.json`.
- **States**: `Enabled`, `Disabled`, `NeedsReview`, `Incompatible`, `Invalid`, `Conflict`, evaluated in a fixed order.
- **Packaging**: `.yaapic-plugin` ZIP, `plugin.yaml` at the root; reproducible `yaapic-cli plugin pack`.
- **Lifecycle**: scan at start-up and on Reload (no watcher); install from file (for me / for this workspace; New, Update,
  Downgrade, Reinstall; consent; atomic write; enabled at once; never runs code); approve; enable/disable; remove; live effect.
- **Manager view**: `ShellSection.Plugins`, rail entry `YiPlugin` above Settings, master-detail layout, palette entries.
- **Plugin authentication**: `AuthKind.Plugin`, `PluginAuthSettings`, YAML `type: plugin` with a `plugin:` section, Auth tab form
  from the manifest fields, missing-plugin behaviour, export and code generation notes.
- **CLI**: same plugins and state; `--no-plugins`; `--trust-workspace-plugins`; `plugin validate` and `plugin pack`.

## Out of scope

Code, UI.

## Acceptance criteria

- [x] `docs/adr/0033-plugins.md` contains every decision above (status Accepted, the five options considered, Native AOT notes: no
  package, no reflection, existing engines and YAML reader).
- [x] `docs/adr/README.md` lists ADR 0033 (added by the milestone 9 merge step, which owns the shared index files).
- [x] No code changed; the build still has 0 warnings.

## Suggested commit message

`docs(adr): add ADR 0033 plugins`
