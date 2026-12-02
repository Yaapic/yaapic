# ADR 0022: Command-line runner

Status: Accepted

See also: [ADR 0010](0010-secret-vault.md), [ADR 0011](0011-distribution-and-updates.md), [ADR 0018](0018-collection-runner.md). The
command-line runner cards of milestone 6 (M6-66 to M6-74) implement this ADR; it is their reference.

## Context

CI pipelines need to run a folder of a workspace without the window and get a report. The Runner core (`Yaapic.Core.Runner`) has no
UI dependency, so a headless entry point can reuse it.

## Options considered

1. **Where the entry point lives.**
   - *A separate `yaapic-cli` executable (chosen).* A real console application, Native AOT, small start-up, no UI stack.
   - A `run` verb on the app executable. Rejected: a WinUI GUI-subsystem executable has no console, and the start is heavier.
   - A .NET global tool. Rejected: not Native AOT, and the agent would need the SDK.
   - Not now. Rejected: CI use was requested.
2. **How secrets reach a headless run.**
   - *Environment variables `YAAPIC_VAR_<name>` (chosen, default, may be revisited).* Works in every CI system; the vault is
     never opened.
   - A vault file plus a passphrase. Not chosen now: the vault is per user and machine (DPAPI, keychain, prompt); revisit if a user
     needs the vault itself in CI (`YAAPIC_VAULT_PASSPHRASE`).
   - No secrets. Rejected: most real collections need a token.

## Native AOT risks

None new: no package (the argument parser is hand-written, no `System.CommandLine`); the CLI reuses the AOT-clean Core,
Infrastructure, Scripting and Composition code.

## Decision

### Projects

`src/Yaapic.Cli` (assembly `yaapic-cli`, `OutputType` `Exe`, Native AOT) may reference `Composition`, `Core`, `Domain`,
`Infrastructure` and `Localization`, never an App project. Wiring lives in `Yaapic.Composition.HeadlessComposition`. Read-only run
sources in Core: `StaticRunScopeSource`, `TreeScriptChainProvider`, `RunPlanBuilder.FindFolder`; overrides in `VariableOverrides`;
masking in `FixedSecretRedactor`.

### Command line

`yaapic-cli run <workspace> --folder <path> [options]`

| Option | Value | Default | Range |
|---|---|---|---|
| `<workspace>` | Directory | required | An existing directory |
| `--folder` | `/`-separated folder names, first segment is the collection, ordinal case-sensitive | required | |
| `--environment` | Environment name, ordinal | none | |
| `--iterations` | Integer | The data row count with `--data`, else 1 | 1 to 10 000 |
| `--data` | CSV or JSON file (ADR 0018 rules) | none | |
| `--delay` | Milliseconds | 0 | 0 to 60 000 |
| `--stop-on-failure` | Flag | off | |
| `--reporter` | `junit` or `json` | none | |
| `--output` | File path; requires `--reporter` | The report's suggested file name in the current directory | |

`--opt value` and `--opt=value` both work; options may come in any order after the workspace. `--help`/`-h` and `--version`
anywhere print and exit 0.

### Exit codes

| Code | Meaning |
|---|---|
| 0 | Every request passed or was skipped |
| 1 | At least one request failed or errored, or the run failed |
| 2 | Usage error |
| 3 | Input or I/O error (workspace, folder, environment, data file, report) |
| 4 | Unexpected error |
| 130 | Canceled (Ctrl+C, SIGTERM) |

Precedence: 130 (canceled) > 3 (report could not be written) > 1 > 0.

### Read-only run

`PersistVariables` is always `false`; no history; the workspace is never created or modified (`Workspace.EnsureCreated` is not
called, the session file and `.yaapic/` are not read or written); the active environment of the app is ignored. Variable changes
made by scripts live for the run only.

### Secrets (default, may be revisited)

- The vault is never opened; secret variables have an empty value.
- `YAAPIC_VAR_<name>` overrides variable `<name>` in the environment layer: it wins over environment, collection and globals values
  (data rows and script locals still win). Without `--environment` the overrides form an unnamed in-memory environment.
- Every override value is treated as a secret: masked (`••••`) in console lines and test messages (values of at least four characters).
- Each enabled secret row without a value and without an override gets a warning on stderr, not an error.
- No `--var name=value` option: values on a command line show in process lists and CI logs.

### Authentication

Everything that needs no user interaction works. The OAuth 2.0 authorization-code flow fails the request with "yaapic-cli cannot open
a browser: the OAuth 2.0 authorization code flow needs an interactive sign-in. Use client credentials or password, or pass a token
with YAAPIC_VAR_<name>." Client certificates come from the per-user certificate list as in the app; a certificate whose passphrase
is in the vault cannot be loaded (the send errors with the loader's message).

### Output

Plain text, English only (CI logs; the app's FR/EN catalogue is not used). Progress and summary on stdout, warnings and errors on
stderr.

### Distribution

`yaapic-cli-<version>-<rid>.zip` per OS (`win-x64`, `linux-x64`, `osx-arm64`) on the GitHub Release, with the native script engines
next to the executable; checksums in the existing `SHA256SUMS-<rid>.txt`; no Velopack, no auto-update; unsigned.

### Out of scope

Running from the vault, `--var` on the command line, HTML or several reporters at once, choosing requests inside the folder,
running load tests, mock servers or monitors headless, an installer or package-manager package (winget, Homebrew, apt).
