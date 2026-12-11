# M9-53: CLI: plugins in runs and the `plugin` command

Status: done
Platform: any
Depends on: M9-37, M9-47, M9-52

## Goal

`yaapic-cli run` signs requests with plugin auth methods the same way the app does, CI can opt in to workspace plugins explicitly, and
plugin authors can validate and pack a plugin from the command line (ADR 0033, "Command-line runner"; ADR 0034, "CLI").

## Design decisions

- Read first: ADRs 0022, 0033, 0034, M9-38, M9-49, M9-52, `src/Yaapic.Cli/CliArgumentParser.cs`, `CliProgram.cs`, `RunCommand.cs`,
  `CliTypes.cs`, `src/Yaapic.Composition/HeadlessComposition.cs`, `tests/Yaapic.Cli.Tests/`.
- `run` options: `--no-plugins` (no catalog reload, no plugin auth method: a plugin-auth request fails with the M9-47 "not installed or
  not enabled" message), `--trust-workspace-plugins` (sets `PluginCatalog.TrustWorkspace = true`; nothing is written). They cannot
  be combined ("--no-plugins and --trust-workspace-plugins cannot be used together"). Without them: user `Enabled` plugins and
  workspace plugins approved on this machine. The catalog is reloaded once before the run; each plugin that is not `Enabled` is
  listed on stderr only when a request of the run uses it.
- Plugin console lines go to stderr prefixed with `[plugin:<id>]`, redacted, only with the existing verbose option if the CLI has one,
  else always for `warn` and `error` levels only.
- New command `plugin` (the parser switches on the first argument as it does for `run`):
  - `yaapic-cli plugin validate <path>`: a folder or a `.yaapic-plugin` file; prints `OK <id> <version>` or one problem per line
    (package rules, manifest errors, entry script missing, then warnings prefixed `warning:`); exit 0 when valid (warnings allowed),
    1 when not, 2 for usage errors. Compatibility with the running CLI version is reported as a warning, not an error.
  - `yaapic-cli plugin pack <folder> [--output <file>]`: validates (fails like `validate`), then writes
    `<id>-<version>.yaapic-plugin` in the current directory or `--output`, with `ZipPluginPackageWriter`; prints the path and the
    content hash.
- `--help` text documents the new options and command.

## Out of scope

Installing or approving plugins from the CLI (use the app), listing plugins.

## Acceptance criteria

- [x] `Yaapic.Cli.Tests`: parser accepts and rejects the new options and command forms; a run over a loopback server with an approved
  user plugin signs the request (header checked by the server); the same run with `--no-plugins` fails that request with the message;
  an unapproved workspace plugin fails the request, and passes with `--trust-workspace-plugins` (and `plugins.json` is unchanged
  afterwards); `validate` on a valid folder, an invalid folder and a package (exit codes and output); `pack` output is identical when
  run twice and validates.
- [x] AOT publish of `Yaapic.Cli`: 0 IL2xxx/IL3xxx warnings; 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(cli): use plugins in runs and add the plugin command`
