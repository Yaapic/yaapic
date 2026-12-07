# M9-96: Command line: sub-flows in `yaapic-cli flow`

Status: done
Platform: any
Depends on: M9-94, M9-95

## Goal

Run flows that call other flows from `yaapic-cli flow`: resolve called flows from the same workspace, validate the calls, print nested
steps (ADR 0037, "Command line").

## Design decisions

- Read first: ADR 0037; M9-14; `src/Yaapic.Cli/FlowCommand.cs` and its progress printer, `tests/Yaapic.Cli.Tests/`.
- Resolver: `ListFlowResolver(listing.Flows)` passed in `FlowRunOptions.Flows` (read-only: nothing is written).
- Validation: `Validate(root)` plus `ValidateCalls(root, listing.Flows)`; errors exit 3 as today. `requestNotFound` warnings for the
  root and for every flow reachable through `flow` nodes (visited set), printed "warning: {flow name} > {node name}: {text}" for called
  flows. English texts for the new codes as CLI constants (ADR 0022 "Output"), for example `flowNotFound` "the called flow no longer
  exists", `subFlowCycle` "the sub-flow calls this flow again (cycle)".
- Progress: nested step lines indented two more spaces per `Depth`; a `flow` step line reads `{mark} {index}. {node name} (flow:
  {called flow name})` and is printed when the step ends, after its nested steps. The summary line counts every step (unchanged code).
- `--flow` matching, options and exit codes are unchanged.

## Out of scope

Running several flows, the app.

## Acceptance criteria

- [x] Command tests with a temporary workspace and the loopback server: a root calling a child that logs in and outputs a token, used by
  the next root request, exits 0 and prints the nested lines indented; a failing nested assert exits 1; a missing called flow and a
  cycle exit 3 with their error lines; a missing request inside a called flow prints the prefixed warning; the JSON report has
  `parent`/`subFlow`; the workspace files are unchanged after the run (hashes).
- [x] AOT publish of `yaapic-cli` for the host RID: 0 IL2xxx/IL3xxx warnings.
- [x] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(cli): run sub-flows`
