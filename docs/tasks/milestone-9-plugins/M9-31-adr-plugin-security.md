# M9-31: ADR 0034: plugin security

Status: done
Platform: any
Depends on: M9-30

## Goal

Write ADR 0034: what a plugin can reach, how the user consents, how a changed plugin is detected, how packages are checked and which
risks are accepted. Docs only. The decisions below are final and were written together with the cards, hence `done`.

## Design decisions (recorded in the ADR)

- **Threats**: code running on workspace open, file/process/socket access, secret exfiltration, hangs and crashes, zip slip, zip
  bombs and symlinks, silent change after approval, impersonation.
- **Options considered**: trust on install (rejected), signed plugins only (deferred: no registry, no keys), sandboxed engines plus
  default-deny permissions plus per-version consent bound to a content hash (chosen).
- **Sandbox**: the ADR 0009 engine sandbox, a plugin prelude with its own `PluginHostOps`, a fresh runtime per call, engine threads
  only.
- **Limits** per call kind (code generator 2 s, sniff 1 s, import and export 15 s and 128 MiB, auth 10 s and 10 `http.send` calls),
  console caps, 20 MiB input, 5 MiB HTTP body read; failures never throw into the UI and write a `warn` console line.
- **Permissions**: default deny; only `network` (host patterns) in v1; other names make the plugin `Invalid`; `http.send` exists in
  auth method calls only; pattern grammar; per-call checks (https except loopback, granted host, no redirects, no cookies, no client
  certificate); granted vs declared hosts.
- **Secrets**: no vault, variable or file API; what each call kind sees; redaction of console and errors; the auth method network
  channel is the consented residual risk.
- **Trust**: approval per user and location (`user/<id>`, `workspace/<workspaceId>/<id>`) in `plugins.json`; content hash algorithm;
  consent dialog text and buttons; CLI `--trust-workspace-plugins`; no signing, "(not verified)" publisher.
- **Packages**: entry count and size limits, ratio, sizes counted while inflating, path rules, symlinks refused, atomic install.
- **Accepted limits**: engine memory safety, consented exfiltration channel, unverified names, slow plugins, readable code, no
  auto-disable, no audit log.

## Out of scope

Code, UI.

## Acceptance criteria

- [x] `docs/adr/0034-plugin-security.md` contains every decision above (status Accepted, the three options, Native AOT notes).
- [x] `docs/adr/README.md` lists ADR 0034 (added by the milestone 9 merge step).
- [x] No code changed; the build still has 0 warnings.

## Suggested commit message

`docs(adr): add ADR 0034 plugin security`
