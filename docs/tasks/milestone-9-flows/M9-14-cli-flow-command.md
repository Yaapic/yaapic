# M9-14: Command line: `yaapic-cli flow`

Status: done
Platform: any
Depends on: M9-06, M9-11, M9-12

## Goal

Run a flow of a workspace from a terminal or a CI pipeline and get a JUnit or JSON report (ADR 0032, "Command line").

## Design decisions

- Read first: ADR 0022, ADR 0032; `src/Yaapic.Cli/` (`CliArgumentParser.cs`, `CliTypes.cs`, `CliProgram.cs`, `RunCommand.cs`,
  `ConsoleRunProgress.cs`), `src/Yaapic.Composition/HeadlessComposition.cs`, `src/Yaapic.Core/Runner/StaticRunScopeSource.cs`,
  `VariableOverrides`, `FixedSecretRedactor`; `tests/Yaapic.Cli.Tests/`.
- Parser: a second command kind `Flow` with `FlowArguments(string Workspace, string Flow, string? Environment, CliReporter? Reporter,
  string? Output)`. Options `--flow` (required), `--environment`, `--reporter`, `--output` with the ADR 0022 rules (`--opt value` and
  `--opt=value`, any order, `--output` requires `--reporter`, `--help`/`--version` anywhere). `run` options that make no sense for a
  flow (`--folder`, `--iterations`, `--data`, `--delay`, `--stop-on-failure`) are usage errors "Option '{0}' is not valid for the flow
  command.". `--help` text gains the `flow` usage line and its options.
- `HeadlessComposition`: also builds `FileFlowStore`, `FlowScriptRunner`, `TreeFlowRequestResolver` (over the loaded roots) and
  `FlowRunner` on the same read-only scope source, redactor and overrides as `run`.
- `src/Yaapic.Cli/FlowCommand.cs`:
  1. Load the workspace like `RunCommand` (environment, overrides, secret-row warnings).
  2. `IFlowStore.ListAsync`; listing warnings to stderr. Find the flow: a GUID equal to an id, else names equal (ordinal); none ->
     exit 3 "No flow named '{0}'."; several -> exit 3 "Several flows are named '{0}'; use the id.".
  3. `FlowValidator.Validate` plus `requestNotFound` warnings (`TreeFlowRequestResolver`); errors -> each on stderr as
     "error: {node name}: {code text}" and exit 3; warnings -> stderr "warning: ...", continue. Code texts: English constants in the CLI
     (the app catalogue is not used, ADR 0022 "Output").
  4. `FlowRunner.RunAsync` with `FlowRunOptions(PersistVariables: false)` and Ctrl+C/SIGTERM cancellation as `run`.
  5. Progress on stdout, one line per step: `  {outcome mark} {index}. {node name} ({kind})` then for requests ` {status} {ms} ms`,
     failed tests indented below, an error indented below; marks as `ConsoleRunProgress` uses.
  6. Summary line: "{steps} steps, {requests} requests, {testsPassed} tests passed, {testsFailed} failed, {errors} errors in {duration}".
  7. Report: `FlowReportJson`/`FlowReportJUnit` to `--output` or the suggested name in the current directory; a write failure exits 3.
  8. Exit code: 130 canceled > 3 report not written > 1 when `FlowRunSummary.HasFailures` > 0.

## Out of scope

Running several flows, data files, the app.

## Acceptance criteria

- [x] Parser tests in `Yaapic.Cli.Tests`: valid forms, missing `--flow`, `--output` without `--reporter`, a `run`-only option, help and
  version.
- [x] Command tests with a temporary workspace and the loopback server of the end-to-end tests: a passing flow exits 0 and prints its
  steps; a failing assert exits 1; unknown and ambiguous names exit 3; an invalid flow (no start) exits 3 with the error line; a JSON and
  a JUnit report are written and parse; the workspace files are unchanged after the run (hashes before/after); `YAAPIC_VAR_token` reaches
  a request header and is masked in the output.
- [x] AOT publish of `yaapic-cli` for the host RID: 0 IL2xxx/IL3xxx warnings; `yaapic-cli flow --help` runs from the published exe.
- [x] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(cli): run flows from the command line`
