# ADR 0034: Plugin security: sandbox, permissions, trust and secrets

Status: Accepted

See also: [ADR 0033](0033-plugins.md) (the plugin model this ADR protects), [ADR 0009](0009-scripting.md) (engine sandbox and
limits), [ADR 0010](0010-secret-vault.md) (vault, redaction, accepted limits). The milestone 9 plugin cards M9-30 to M9-59
implement it.

## Context

Plugin code is written by third parties and reaches Yaapic as a downloaded file or inside a cloned Git repository. Opening a
repository must never run code from it. Yaapic holds secrets (the vault, resolved auth fields) and has network access. This ADR
fixes what a plugin can reach, how the user consents, how a changed plugin is detected, how packages are checked, and what is
accepted as residual risk.

## Threats

1. A workspace from Git ships a plugin that runs as soon as the workspace is opened.
2. A plugin reads files, starts processes or opens sockets.
3. A plugin exfiltrates secrets: vault values, variables, resolved auth fields, request data.
4. A plugin hangs, eats memory or crashes Yaapic.
5. A plugin package writes outside its folder (zip slip), is a zip bomb, or holds symbolic links.
6. A plugin silently changes after approval (`git pull`, a file edited by hand).
7. A plugin impersonates a known publisher.

## Options considered

1. **Trust on install, no permissions** (most editor extension systems). Simple; fails threats 1, 3 and 6. Rejected.
2. **Signed plugins only** (publisher keys, signature in the package). Needs a key distribution and a registry Yaapic does not have;
   without trusted keys a signature proves nothing the content hash does not. Deferred.
3. **Sandboxed engines, default-deny permissions, explicit per-version consent bound to a content hash (chosen).**

## Native AOT risks

None: SHA-256 and HMAC from `System.Security.Cryptography`, `ZipArchive` from the framework, `IdnMapping` for host names,
`System.Text.Json` source generators for `plugins.json`.

## Decision

### Sandbox

- Plugin code runs only inside the QuickJS-NG or Lua runtime with the ADR 0009 sandbox: no file system, no `require` or module
  loader, no `process`, `os`, `io`, `package` or `debug`, no timers, Lua text chunks only. The plugin prelude (ADR 0033) is the only
  bridge to the host, through the `__host` function and an op list of its own (`PluginHostOps`); request-script ops are not
  reachable.
- A fresh runtime per call: nothing is shared between calls, plugins or request scripts. Calls run on the engines' dedicated
  threads, never on the UI thread; callers that wrap a call in a synchronous port run it off the UI thread.

### Limits (`PluginLimits`)

| Call | Time | Memory | `http.send` calls | Result size |
|---|---|---|---|---|
| Code generator | 2 s | 64 MiB | 0 | 1 MiB |
| Importer `sniff` | 1 s | 64 MiB | 0 | 1 KiB |
| Importer `import` | 15 s | 128 MiB | 0 | 20 MiB |
| Exporter | 15 s | 128 MiB | 0 | 20 MiB |
| Auth method | 10 s | 64 MiB | 10 | 64 KiB |

Every call: 200 console entries, 8 192 characters per entry (as ADR 0009 truncation), input JSON at most 20 MiB (larger inputs are
refused before the call). An `http.send` response body is read up to 5 MiB (`truncated: true` beyond). A limit hit ends the call
with a failure; Yaapic keeps running. A failure never throws into the UI: code generation shows the error in the code pane, sniff
counts as `none`, import and export raise their normal exceptions with "The plugin {0} failed: {1}", an auth failure fails the send
with "The plugin {0} could not sign the request: {1}". Each failure also writes a `warn` console line with the origin
`plugin:<id>`.

### Permissions

- **Default deny.** v1 has one permission, `network`: a list of host patterns. Other permission names (`files`, `vault`,
  `variables`, `process`, any unknown key under `permissions`) make the plugin `Invalid` ("Unknown permission: {0}.").
- **Where it applies.** `yaapic.http.send` exists only in auth method calls. Code generators, importers and exporters never have the
  network, even when the plugin declares it, because they see whole requests and collections.
- **Host patterns.** `host`, `host:port`, `*.domain` (any depth of sub-domain, not the apex), an IPv4 literal or a bracketed IPv6
  literal. Lower case after IDN mapping (`IdnMapping.GetAscii`). Rejected: a bare `*`, a wildcard not in the leftmost label, a
  wildcard followed by fewer than two labels (`*.com`), schemes, paths, user info. At most 20 patterns.
- **Checks on each `http.send`.** Absolute URL; scheme `https`, or `http` only for `localhost`, `127.0.0.1` and `[::1]`; host (and
  port when the pattern has one) matches a **granted** pattern; redirects are not followed (the plugin sees the 3xx and must call
  again, which is checked again); no Yaapic cookies, no client certificate, the system proxy only; timeout = what is left of the
  call. A denied call throws in the script "The plugin {0} is not allowed to reach {1}." and writes a `warn` console line.
- **Granted vs declared.** Approval stores the granted host list. A version that declares a host not granted goes back to
  `NeedsReview`; the consent dialog marks the new hosts.

### Secrets

- **No vault, variable or file API** for plugins in v1.
- A plugin only sees the input of its call: an auth method sees the resolved request it signs and the resolved values of its own
  fields (which may come from secret variables, exactly as a built-in auth method does); a code generator sees the resolved request
  (as the built-in generators do); an exporter sees the `ExportSource` with secret values blanked (ADR 0016); an importer sees the
  chosen file.
- Plugin console lines, plugin error messages and denied-host messages go through `ISecretRedactor` (ADR 0010).
- Only an auth method can send anything out, only to granted hosts. This is the residual exfiltration channel the user consents to.

### Trust and consent

- **No plugin code runs before approval.** Approval is per user and per location: key `user/<id>` or
  `workspace/<workspaceId>/<id>` (`workspaceId` from `.yaapic/workspace.id`, per clone, ADR 0010), stored in
  `<user data dir>/Yaapic/plugins.json` with the approved version, the content hash, the granted hosts, the enabled flag and the
  time. A workspace cannot approve itself: the file is outside it.
- **Content hash.** SHA-256 over the files sorted by ordinal relative path (`/` separators); for each file the UTF-8 bytes of its path,
  a `\n`, its length in decimal ASCII, a `\n`, then its bytes. Lower-case hex. Any added, removed or changed file gives another hash
  and the plugin is `NeedsReview` until approved again.
- **Consent dialog** (install, update, approve): plugin name and version, publisher with "(not verified)", location, the
  contributions grouped by kind, the network hosts (new ones marked "new") or "No network access", and the text: "Plugins run code
  inside Yaapic. Approve only plugins you trust. Yaapic limits what a plugin can reach, but an authentication plugin sees the
  requests it signs and the values of its fields, and can send them to the hosts listed here." Buttons: **Approve and enable** /
  **Cancel**. Cancel changes nothing.
- **CLI.** `--trust-workspace-plugins` is the explicit, per-run consent for CI (ADR 0033); without it a CLI run uses only what the
  user approved on that machine.
- **Signing.** Not in v1 (option 2). The publisher is shown as "(not verified)" everywhere. A later ADR can add Ed25519 signatures
  with a publisher key list when a registry exists.

### Packages and folders

- A package is a ZIP: at most 200 entries, 10 MiB uncompressed in total, 5 MiB per file, compression ratio at most 100 per entry;
  sizes are counted while inflating, so a lying header cannot bypass them.
- Entry paths: relative, `/` separators, no empty, `.` or `..` segment, no leading `/`, no drive letter, no `\`, `:`, `*`, `?`, `"`,
  `<`, `>`, `|` or control character, segments at most 100 characters and paths at most 260, no Windows reserved name (`CON`, `PRN`,
  `AUX`, `NUL`, `COM1`-`COM9`, `LPT1`-`LPT9`, with or without extension), no two paths equal ignoring case, `plugin.yaml` at the
  root. Entries whose Unix mode marks a symbolic link are refused.
- Installed and workspace folders obey the same rules when scanned (a folder that breaks them is `Invalid`); symbolic links inside
  a plugin folder are refused.
- Installation writes into a temporary sibling folder, then renames; it never writes outside `plugins/<id>/`.

### Accepted limits

- The engines' native code is the sandbox boundary: a memory-safety bug in QuickJS-NG or Lua could be exploited by plugin code
  (the same accepted risk as request scripts, ADR 0010).
- An approved auth plugin with network hosts can send its fields and the requests it signs to those hosts.
- A plugin can show misleading names and publishers; nothing is verified.
- A slow plugin delays the action that called it up to its limit.
- Plugin code is readable on disk; it is not a place for secrets.
- No automatic disabling of a plugin that keeps failing, no audit log of plugin calls.
