# ADR 0033: Plugins

Status: Accepted

See also: [ADR 0034](0034-plugin-security.md) (permissions, trust, sandbox and secrets; read it with this one),
[ADR 0001](0001-script-engines.md) and [ADR 0009](0009-scripting.md) (the engines and the `__host` bridge plugins reuse),
[ADR 0010](0010-secret-vault.md), [ADR 0013](0013-advanced-authentication.md) (`IAuthMethod`),
[ADR 0015](0015-response-diff-and-code-generation.md) (`ICodeGenerator`), [ADR 0016](0016-import-export-architecture.md)
(`IImporter`, `IExporter`), [ADR 0022](0022-command-line-runner.md), [ADR 0023](0023-automation-views-in-main-window.md)
(`ShellSection`). The milestone 9 plugin cards M9-30 to M9-59 implement this ADR; it is their reference.

## Context

Milestone 9 lets people extend Yaapic without changing it: more code generation targets, importers and exporters for in-house
formats, company-specific request signing, shared script snippets. Yaapic is a Native AOT application with no reflection: there is
no JIT, so .NET assemblies cannot be loaded at run time, and MEF or `AssemblyLoadContext` plugins are impossible. Plugins also come
from untrusted places (a download, a cloned Git repository), so the first version must be small and safe by default.

## Options considered

1. **.NET assemblies (`Assembly.LoadFrom`, `AssemblyLoadContext`, MEF).** Impossible under Native AOT (no IL loading, no JIT) and
   built on reflection. Rejected.
2. **Native shared libraries with a C ABI** (`NativeLibrary.Load` plus unmanaged function pointers). AOT-compatible, but a plugin
   runs with every right of the process, can crash Yaapic, must be built per RID by its author and cannot be sandboxed. Rejected.
3. **Out-of-process plugins over stdio JSON-RPC** (`Process` plus source-generated JSON). AOT-compatible and language-neutral, but the
   plugin process has the full rights of the user (no portable sandbox on Windows, macOS and Linux), authors ship one binary per OS,
   and Yaapic must manage start, hang, crash and orphan processes in the app, the Runner and the CLI. Deferred: the manifest
   reserves `runtime.kind: process` and v1 refuses it with a clear message.
4. **WebAssembly** (wasmtime or wasm3 behind P/Invoke). Sandboxed and language-neutral, but a new native dependency per RID, a
   larger download and a host binding layer to write. Deferred.
5. **Script plugins on the shipped QuickJS-NG and Lua 5.4 engines, plus declarative contributions (chosen).** The engines are
   already built, bound with `LibraryImport`, sandboxed (no file system, no process, no module loader) and limited in time and
   memory (ADR 0009). Declarative parts (snippets) need no code at all. Authors already write `yaapic` scripts in these languages.

## Native AOT risks

None new. No package: the manifest is read with the existing `IYamlTreeReader` port (VYaml, ADR 0016), plugin packages with
`System.IO.Compression.ZipArchive`, hashes with `System.Security.Cryptography`, call data with `System.Text.Json` source
generators. Plugin code runs in the existing native engines through the existing `__host` pattern; nothing is generated or
reflected at run time. The M9-32 spike confirms the cost of one fresh runtime per call and the reuse of the bridge.

## Decision

### What a plugin is

A plugin is a folder named after its id, holding `plugin.yaml` (the manifest) and, when it has scripted contributions, one entry
script (`main.js` or `main.lua`, any name the manifest gives). Other files (a `README.md`, licences) are allowed and ignored by
Yaapic, except that they count in the content hash and the size limits (ADR 0034). A plugin never loads a second script file:
there is no `require` or `import`; authors bundle their code into the entry file.

### Manifest (`plugin.yaml`)

```yaml
apiVersion: 1                      # plugin API version; Yaapic 0.6 supports 1 only
id: com.example.acme               # reverse-DNS, lower case
name: ACME tools                   # 1..60 characters
version: 1.2.0                     # SemVer 2.0 (AppVersion rules), build metadata ignored
publisher: Example Ltd             # shown as "not verified"
description: HTTPie code, ACME import and export, ACME request signing.   # optional, <= 300 characters
homepage: https://example.com/acme # optional, https only
license: MIT                       # optional, free text <= 60 characters
engines:
  yaapic: ">=0.6.0 <1.0.0"         # required; space-separated comparators >=, >, <=, <, = (all must hold)
runtime:                           # required when there is a scripted contribution, forbidden otherwise
  language: javascript             # javascript | lua
  entry: main.js
permissions:                       # optional; default deny (ADR 0034)
  network:
    - auth.example.com
    - "*.api.example.com"
contributes:
  codeGenerators:
    - id: httpie
      name: HTTPie
      editorLanguage: shell        # the code editor language id used for highlighting
      function: generateHttpie
  importers:
    - id: acme
      name: ACME collection
      sniff: sniffAcme             # optional; without it the importer is offered by explicit choice only
      function: importAcme
  exporters:
    - id: acme
      name: ACME collection
      fileExtension: .acme.json
      requiresCollection: true
      function: exportAcme
  authMethods:
    - id: hmac
      name: ACME HMAC
      function: signAcme
      fields:
        - name: keyId
          label: Key id
          kind: text               # text | secret | multiline | choice
        - name: secret
          label: Secret
          kind: secret
        - name: algorithm
          label: Algorithm
          kind: choice
          choices: [sha256, sha512]
          default: sha256
  snippets:
    - prefix: acmesig
      name: Check the ACME signature header
      phase: postResponse          # any | preRequest | postResponse
      javascript: |
        yaapic.test("signed", () => yaapic.expect(yaapic.response.headers.has("X-Acme-Signature")).to.be.true);
      lua: |
        yaapic.test("signed", function() yaapic.expect(yaapic.response.headers.has("X-Acme-Signature")).to.be.is_true() end)
```

Rules (M9-34 holds the full list and messages): `id` matches `^[a-z0-9]+(-[a-z0-9]+)*(\.[a-z0-9]+(-[a-z0-9]+)*)+$` and is 3 to 100
characters; contribution ids match `^[a-z0-9][a-z0-9-]{0,39}$` and are unique per kind in the plugin; `function` and `sniff` match
`^[A-Za-z_][A-Za-z0-9_]{0,63}$`; at most 20 contributions per kind, 20 fields per auth method, 100 snippets; the manifest file is at
most 64 KiB. `apiVersion` other than 1 or an `engines.yaapic` range that excludes the running version makes the plugin
`Incompatible`; any other rule broken makes it `Invalid` with every problem listed. Unknown keys are warnings (forward compatible),
never errors, except unknown `permissions` keys, which are errors (ADR 0034).

A contribution is known to the rest of Yaapic by a global id `plugin:<pluginId>/<contributionId>` (for example
`plugin:com.example.acme/httpie`), so it never clashes with a built-in id. `UserPreferences.CodegenTarget` may hold such an id; when
the plugin is gone the code generation view falls back to the first generator, as for any unknown id.

### Extension points (v1)

| Kind | Bridged to | Plugin function | Network |
|---|---|---|---|
| Code generator | `ICodeGenerator` (`CodeGeneratorRegistry`) | `generate(request) -> string` | never |
| Importer | `IImporter` (`ImporterRegistry`) | `sniff(input) -> "none" \| "possible" \| "certain"`, `import(input) -> collection` | never |
| Exporter | `IExporter` (`ExporterRegistry`) | `export(source) -> { files, warnings }` | never |
| Auth method | `IAuthMethod` for the new `AuthKind.Plugin` | `sign({ request, fields }) -> { headers, query } \| { error }` | when granted |
| Snippets | the script editors' snippet list | none (declarative) | n/a |

The adapters live in Core (`Yaapic.Core.Plugins`) and implement the existing ports, so the views, the Runner, monitors, protocol
handshakes (ADR 0024) and the CLI use plugin contributions with no special case. The data shapes passed to and returned by plugin
functions are JSON objects fixed by `apiVersion: 1` (M9-44, M9-45, M9-47 give them field by field); a shape change needs
`apiVersion: 2`.

Not in v1 (each needs its own ADR): themes (Yaapic has no theme system beyond the accent, ADR 0012), response viewers and sidebar
tools (would need plugin UI; there is no safe AOT UI host), pre-request or global request hooks, custom protocols, variable
functions, CLI reporters, process and WebAssembly plugins, a plugin registry or marketplace, update checks for plugins.

### Plugin script API

A plugin call runs in a fresh engine runtime (no state survives between calls or across plugins) with a **plugin prelude**, not the
request-script prelude: `yaapic.request`, `yaapic.response`, variables, `yaapic.test`, `yaapic.sendRequest` and the vault do not
exist. The prelude offers, in JavaScript and Lua with the same names (Lua calls use dots, as in ADR 0009):

- `yaapic.plugin`: `{ id, version, apiVersion }`;
- `console.log/info/warn/error`: lines in the Yaapic console with the origin `plugin:<id>`, redacted like script output;
- `yaapic.crypto.sha256(text)`, `sha512(text)`, `hmac(algorithm, key, data)` (`sha1`, `sha256`, `sha512`; UTF-8 strings; lower-case
  hex), `hmacBase64(algorithm, key, data)`;
- `yaapic.base64.encode(text)`, `yaapic.base64.decode(text)` (UTF-8), `yaapic.uuid()`, `yaapic.time.now()` (Unix milliseconds);
- `yaapic.json.encode/decode` (Lua only; JavaScript has `JSON`), `yaapic.null` (Lua);
- `yaapic.http.send({ method, url, headers, body }) -> { status, headers, body, truncated }`: synchronous, available in auth method
  calls only and only towards granted hosts (ADR 0034).

Call protocol: the prelude is evaluated, then the entry script, then the named global function is called with one argument (the
JSON input decoded to an object or table); its return value is JSON-encoded and returned to Core. In JavaScript an `async` function
or a returned Promise is awaited by draining the job queue. A missing function fails with "The plugin has no function {0}.".

### Where plugins live

- **For the user**: `<user data dir>/Yaapic/plugins/<id>/` (the same base as `preferences.json`, ADR 0010 paths).
- **For a workspace**: `<workspace>/plugins/<id>/`, committed with the workspace so a team shares it. A workspace plugin never runs
  before the user approves it on this clone (ADR 0034).
- A folder whose name differs from the manifest id is `Invalid`. Folders starting with `.` and symbolic links are skipped.
- One id is loaded once. When the same id exists for the user and in the workspace, the user copy is used and the workspace copy is
  shown with state `Conflict` ("Also installed for you; your copy is used.").
- The per-user state (approval, granted hosts, enabled flag) lives in `<user data dir>/Yaapic/plugins.json`, never in the workspace
  (ADR 0034).

### States

`PluginState`: `Enabled`, `Disabled`, `NeedsReview` (never approved, or its files changed since approval), `Incompatible`, `Invalid`,
`Conflict`. They are evaluated in this order: `Invalid`, `Incompatible`, `Conflict`, `NeedsReview`, `Disabled`, `Enabled`. Only
`Enabled` plugins contribute.

### Packaging

A plugin package is a ZIP file with the extension `.yaapic-plugin` and `plugin.yaml` at its root. Package rules (paths, sizes,
zip-bomb and symlink checks) are in ADR 0034. `yaapic-cli plugin pack <folder>` writes `<id>-<version>.yaapic-plugin` with entries in
ordinal path order and a fixed timestamp, so a pack is reproducible; any ZIP tool also works.

### Lifecycle

- **Scan**: at start-up, after the workspace loads, and on the manager's **Reload**. There is no file-system watcher: after a
  `git pull` the user presses Reload (or restarts).
- **Install from file** (manager, palette): the user picks a `.yaapic-plugin` and a target (**For me**, default, or **For this
  workspace**, disabled without a workspace). Yaapic reads and validates the package, compares it with an installed copy of the same
  id at that target (`New`, `Update`, `Downgrade`, `Reinstall`), shows the consent dialog (ADR 0034), writes the folder atomically
  (temporary sibling folder, then rename; the previous version is restored on failure) and records the approval: the plugin is
  `Enabled` at once. Installing never runs plugin code. An `Invalid` or `Incompatible` package is refused with its problems.
- **Approve** (state `NeedsReview`): the consent dialog, then `Enabled`.
- **Enable / disable**: a toggle, effective at once.
- **Remove**: after a confirmation, deletes the folder and the state entry. For a workspace plugin the confirmation says "This
  deletes the plugin from the workspace; commit the change to remove it for your team."
- Changes apply **live**: the registries read the current contributions (M9-43), so no restart is needed. A call already running
  finishes with the code it started with.

### Manager view

- `ShellSection.Plugins` (after the values other milestone 9 tracks add), shown like the automation views (ADR 0023): the request
  area and the sidebar are hidden, the rail, title bar, banners, console and status bar stay; not saved in the session.
- Rail: a **Plugins** entry (`YiPlugin`, tooltip and accessible name `plugins.title` "Plugins") in the bottom group, just above
  Settings, because it manages the app rather than being a tool.
- Layout: a toolbar (**Install from file...**, **Reload**), a list on the left (name, version, location badge "For me" or
  "Workspace", state badge, enabled toggle) and the details on the right (name, version, id, publisher "(not verified)",
  description, homepage, folder path, state and its reason, problems, compatibility range, contributions grouped by kind, network
  hosts or "No network access", **Approve**, **Remove**). Empty state: "No plugins installed. Install a .yaapic-plugin file or add
  one to the workspace plugins folder."
- Palette: "Plugins" (shows the section) and "Install plugin from file...".
- The view models (`Yaapic.ViewModels.Plugins`) and every rule live below the views; WinUI and Avalonia only render.

### Authentication plugins in requests

- `AuthKind.Plugin`; `RequestAuth.Plugin` (`PluginAuthSettings(string PluginId, string MethodId, IReadOnlyList<KeyValueEntry>
  Fields)`). File format, still `version: 1`:

  ```yaml
  auth:
    type: plugin
    plugin:
      id: com.example.acme
      method: hmac
      fields:
        keyId: "{{acmeKeyId}}"
        secret: "{{acmeSecret}}"
        algorithm: sha256
  ```

- Field values are resolved like other auth fields (`{{variables}}`, secret variables, the locked-vault warning). The request is
  signed when it is sent, after resolution, like OAuth 2.0 (`PendingAuth`).
- The Auth tab lists the enabled plugin auth methods after the built-in kinds ("ACME HMAC (ACME tools)") and draws a form from the
  manifest fields (secret fields masked with reveal, multiline, choice). A request whose plugin is missing or disabled keeps its
  fields, shows them as text rows and a warning, and its send fails with "The plugin {0} that signs this request is not installed or
  not enabled.".
- Export: built-in exporters drop plugin auth with one report warning per request; code generation adds the note "Signed by the
  plugin {0}; not reproduced.".

### Command-line runner

- `yaapic-cli run` loads the same plugins and the same `plugins.json`: user plugins that are `Enabled`, workspace plugins that are
  approved on this machine. `--no-plugins` loads none. `--trust-workspace-plugins` treats every valid, compatible workspace plugin
  not in `Conflict` as approved with its declared permissions, for this run only, and writes nothing (for CI, where there is no user
  state). Only auth methods are used by a run.
- `yaapic-cli plugin validate <folder|file>` checks the manifest and package rules and prints every problem (exit 0 valid, 1
  invalid). `yaapic-cli plugin pack <folder> [--output <file>]` validates, then writes the package.

### Out of scope (v1)

Signing (ADR 0034), a registry, marketplace or update checks, process and WebAssembly plugins, themes, viewers, sidebar tools,
request hooks, plugin settings pages, plugin-to-plugin calls, more than one entry script, a file-system watcher, localisation of
plugin texts.
