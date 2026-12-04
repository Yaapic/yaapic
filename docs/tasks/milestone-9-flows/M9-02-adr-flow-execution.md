# M9-02: ADR 0032: flow execution, results, reports and command line

Status: done
Platform: any
Depends on: M9-01

## Goal

Write ADR 0032, the reference for how a flow runs (payload, traversal, nodes, variables), what a run produces (results, progress,
reports) and how `yaapic-cli` runs a flow. Docs only. The decisions below are final.

## Design decisions (to record in the ADR)

- **Request nodes send through `RunStepExecutor`** (same step as the Runner: scripts, auth, certificates, redaction, limits, variable
  state, persistence). Options considered: `RunStepExecutor` (chosen) vs `ScriptedRequestSender` directly.
- **Traversal**: sequential depth-first on an explicit stack, edges of a port in file order, one run per arrival, `forEach`
  continuation frames, `end` stops the run as `Completed`, step guard 10 000, unconnected `error` port fails the run, other unconnected
  ports end the branch, cancellation never throws. Options considered: parallel and breadth-first (rejected).
- **Payload** `FlowPayload(StatusCode, Headers, Body, RequestId, Error)` and what each kind emits.
- **Flow variables** are the iteration data layer (`ScriptRunContext.Data`): no engine change; script locals are copied into the flow
  variables after a node through a new `ScriptedSendReport.Locals`. Option rejected: a `yaapic.flow` API in both engines.
- **Nodes**: request (`IFlowRequestResolver`, missing request error, protocol requests skipped), script (post-response block via
  `ScriptEngineRegistry`, input payload as request/response), condition, assert (one test per check), setVariable (missing value clears
  with a warning), delay (`TimeProvider`).
- **Results**: `FlowStepOutcome`, `FlowStepResult`, `FlowRunResult` (`RunStatus` `Completed`/`Canceled`/`Failed`), `FlowRunSummary`,
  `FlowRunProgress`; one run at a time; close prompt extended.
- **Reports**: own JSON (`yaapic-flow-run/1`) and JUnit writers, flow variable values never written; file names.
- **Command line**: `yaapic-cli flow <workspace> --flow <name-or-id> [--environment] [--reporter] [--output]`, ADR 0022 rules and exit
  codes, ambiguity and validation errors exit 3.
- **Out of scope**: monitors and load tests of flows, iterations and data files, parallel branches, sub-flows, HTML reports, debugging.

## Out of scope

Code, UI. `docs/adr/README.md` lists ADR 0032 (added by the milestone 9 merge step).

## Acceptance criteria

- [x] `docs/adr/0032-flow-execution.md` contains every decision above (status Accepted, options considered, Native AOT notes).
- [x] No code changed; the build still has 0 warnings.

## Suggested commit message

`docs(adr): add ADR 0032 flow execution`
