# ADR 0032: Flow execution, results, reports and command line

Status: Accepted

See also: [ADR 0031](0031-flows.md) (model, file, editor), [ADR 0018](0018-collection-runner.md), [ADR 0009](0009-scripting.md),
[ADR 0022](0022-command-line-runner.md), [ADR 0021](0021-monitors.md). The Flows cards of milestone 9 (M9-01 to M9-26) implement it.

## Context

A flow (ADR 0031) is a directed graph whose edges carry data. Running it must send requests exactly like the request editor and the
Runner do, give scripts the same API, keep the variable rules of ADR 0018, never hang on a cycle, and produce results that the UI, a
report file and a CI exit code can use.

## Options considered

1. **How a request node sends.**
   - *Through `RunStepExecutor` (chosen).* The Runner's step: request, folder and collection scripts, authentication, certificates,
     redaction, script limits, `RunVariableState` and persistence. A flow send is identical to a Runner send.
   - Calling `ScriptedRequestSender` directly. Rejected: re-implements the step's variable and result mapping.
2. **Traversal.**
   - *Sequential depth-first on an explicit stack (chosen).* Deterministic (results are reproducible and testable), no thread-safety
     issue in `RunVariableState` (not thread-safe), no stack overflow on long chains or loops.
   - Parallel branches. Rejected for now: shared variables would race, and results would depend on timing.
   - Breadth-first. Rejected: a `forEach` item would not finish its branch before the next item starts.
3. **Flow variables.**
   - *The iteration data layer (chosen).* The flow's variables are passed as `ScriptRunContext.Data`; `RunStepExecutor` already
     overlays it between local and environment, so `{{name}}`, `yaapic.variables.get` and `yaapic.iterationData` see them with no
     engine change. Scripts write flow variables with the local layer (`yaapic.variables.set`): the local values a script leaves are
     copied into the flow variables after the node.
   - A new `yaapic.flow` script API. Rejected: a change in both engines (JavaScript and Lua), the converter and autocompletion for the
     same effect.
4. **Reports.**
   - *Own writers with the Runner's conventions: JSON `yaapic-flow-run/1` and JUnit (chosen).* A flow step is not always a request
     (a script or an assert node has tests but no method or URL).
   - Mapping a flow run to a `RunResult` and reusing the Runner writers. Rejected: non-request steps would need a fake method and URL.

## Native AOT risks

None new: Core code only, `Utf8JsonWriter` and `XmlWriter` for reports, the existing script engines and sender. No package.

## Decision

### Layers

`Yaapic.Core.Flows`: `FlowPayload`, `FlowValueReader`, `FlowScriptRunner`, `FlowRunner`, `FlowRunResult` and its parts,
`FlowReportJson`, `FlowReportJUnit`, `IFlowRequestResolver` and `TreeFlowRequestResolver`. The port `IFlowStore` lives in
`Yaapic.Core.Storage`, its file implementation in Infrastructure. View models in `Yaapic.ViewModels.Flows`. Pure Core: no file access, no
UI, clock through `TimeProvider`.

### Payload

What a node emits on a port and an edge carries: `FlowPayload(int? StatusCode, IReadOnlyList<KeyValueEntry> Headers, string? Body,
Guid? RequestId, string? Error)`; the parsed JSON root of `Body` is computed once, lazily. `start` emits an empty payload. A `request`
node emits its response (`out`, also when tests failed or the request was skipped: then no response) or the error (`error`).
`forEach` emits each item as a payload whose `Body` is the item's JSON text (`item`), then its own input (`done`). Every other node
passes its input through.

### Traversal

- A stack of work items, starting with (`start`, empty payload). Pop an item, execute the node, choose the port; push the targets of the
  port's edges in **reverse file order**, so they run in file order (fan-out is sequential). A node reached by several edges runs once
  per arrival (no join).
- `forEach` reads its source (a JSON array; anything else is a node error "The for-each source is not a JSON array."), keeps the first
  `maxItems` items and pushes a continuation: each item's subgraph runs to its end before the next item starts, then `done` runs.
  Before each item the variable `itemVariable` is set to the item (a string as is, anything else as compact JSON) and
  `{itemVariable}Index` to its zero-based index. Nested `forEach` nodes work the same way.
- `end` stops the whole run at once, status `Completed`; pending branches are dropped.
- The run ends when the stack is empty. Step guard: more than 10 000 executed nodes stop the run with status `Failed` and "The flow was
  stopped: more than 10000 steps (loop?)".
- An `error` port without an edge: the run stops, status `Failed`, error "Node '{0}' failed: {1}". A `fail` port without an edge: the
  branch ends (the assertion failure is in the results). Any other port without an edge: the branch ends.
- Cancellation (Stop, Ctrl+C) ends the run with status `Canceled` and keeps the steps already done; it never throws.

### Nodes

- `request`: `IFlowRequestResolver.Find(requestId)` gives the `RunItem` (request and folder path); a missing request is a node error
  "The request of node '{0}' no longer exists.". The step runs `RunStepExecutor.ExecuteAsync` with the run's `RunVariableState`, a
  `ScriptRunContext(0, 1, flowVariables, InRunner: false)` (so `setNextRequest` keeps its "outside the Runner" warning), the run's
  persistence option and default limits. Outcome `Error` -> port `error`; `Passed`, `Failed`, `Skipped` -> port `out`. Protocol
  (non-HTTP) requests are `Skipped` as in the Runner.
- `script`: runs the block once as a post-response script through `ScriptEngineRegistry`, with the response of the input payload (none
  when it has no status) and a synthetic empty `GET` request named after the node (the payload does not keep the sent request), the
  same overlaid scopes as a request node, the
  writable scopes of the input payload's request (none: environment and globals), `yaapic.sendRequest` allowed. Tests count as the
  node's tests; an error, timeout or memory limit -> port `error`, else `out`.
- `condition`: the enabled checks with `match` (`all`: every one, `any`: at least one; none enabled: true) -> `true` or `false`.
- `assert`: each enabled check is one test (passed or failed with "expected {operator} {value}, got {actual}"); all passed -> `pass`,
  else `fail`, outcome `Failed`.
- `setVariable`: each assignment sets the flow variable to the first value read (body values: strings unquoted, other JSON compact, as
  mock conditions); no value: the variable is removed and the step gets the console warning "No value for '{0}': the variable was
  cleared.".
- `delay`: waits `delayMs` through `TimeProvider`.

### Variables

- Flow variables: a run starts with the flow's enabled `variables`, then `setVariable`, `forEach` and scripts change them; they live for
  the run only and are never saved.
- After a `request` or `script` node, the local variables its scripts left (`ScriptedSendReport.Locals`, a new member) are copied into
  the flow variables; changes to environment, collection and globals go to `RunVariableState` and are persisted when "Keep variable
  values" is on (app default on, as the Runner; always off on the command line).
- Resolution order for a request in a flow: local, **flow**, environment, collection, globals, dynamic. The environment is the active
  one in the app, `--environment` on the command line.

### Results

- `FlowStepOutcome`: `Passed`, `Failed` (a test or assertion failed), `Error`, `Skipped`.
- `FlowStepResult`: index (0-based execution order), node id, node name, kind, outcome, port taken (null when the run stopped there),
  duration, `RunRequestResult?` (request nodes), tests, console entries, error.
- `FlowRunResult`: flow id and name, start time, duration, `RunStatus` (`Completed`, `Canceled` or `Failed`; the other values are not
  used), error, steps, final flow variables (names only in reports, see below).
- `FlowRunSummary`: steps, requests sent, steps failed, steps in error, tests passed and failed, total duration; `HasFailures` is true
  when a step failed or errored or the status is `Failed`.
- Progress: `FlowRunProgress(FlowStepResult? Step, Guid? RunningNodeId, int StepCount)` after each step and when a node starts.
- One flow run at a time in the app; showing another section does not stop it; closing Yaapic during a run asks first (ADR 0023 rule,
  message extended to flows).
- Console: every step's console lines go to the shared console panel, as for the Runner.
- Kept details (amendment, flows UX audit F-10 and F-11): with `FlowRunOptions.KeepDetails` (the app sets it; the command line does
  not), a request step keeps its `HttpResponseData` in `FlowStepResult.Response`, the body cut to the first 256 KB
  (`FlowLimits.MaxKeptResponseBytes`, `IsResponseTruncated`), and a run keeps at most 16 MB of bodies
  (`FlowLimits.MaxKeptResponseBytesPerRun`); later responses are not kept and the step says so. The response is shown as received, as
  in the response panel. `FlowRunResult.Variables` keeps the final flow variables of the run with their values (vault values masked by
  the run's `ISecretRedactor`, as console lines are; secret rows of the flow are masked by the view) and the name of the node that set
  each last (none for an initial value). Both stay in memory for the results panel (Response section of the step details, Variables
  view) and are never written to reports. The step details show the request line (method and URL template) and "Open request".
- Run history and Send again (amendment, flows UX audit F-21 phase 1 and F-22): `FlowRunHistory` (Core) keeps the last
  `FlowLimits.MaxRunsPerFlow` (5) `FlowRunResult`s of each flow for the session, newest first, in the app's memory only. Because five
  runs could hold five times the per-run bodies, the history also caps the kept bodies of all its runs at
  `FlowLimits.MaxKeptResponseBytesPerSession` (32 MB): beyond it, the oldest runs lose their `Response`s (steps, tests and variables
  stay) until it fits. A run picker in the results header (shown from two runs) redisplays a kept run: rows, canvas marks, variables
  and summary. "Send again" on a request step sends that step's saved request alone through `RunStepExecutor`, with a fresh
  `RunVariableState`, the run's final flow variables as the data row and nothing persisted; the new response, tests and console
  replace the step's on screen only (kept within the 256 KB per step and 16 MB per run limits), the stored run and the reports keep the
  original. "Run from here" and a failed-step diff between runs are not done.

### Reports

- JSON: `"schema": "yaapic-flow-run/1"`, deterministic, UTF-8 without BOM, `\n`: `flow` (id, name), `startedAt`, `durationMs`,
  `status`, `error`, `summary`, `steps` (index, node id, name, kind, outcome, port, durationMs, and for request steps `method`, `url`
  template, `status`, `sizeBytes`; tests; error). Flow variable values are never written (they may hold tokens).
- JUnit XML: one `<testsuite>` per step that has tests or an error, named `{index} / {node name}`; one `<testcase>` per test; a step
  error as `<testcase name="step">` with `<error>`; properties `kind`, plus `method`, `url` for request steps.
- File names: `<flow-slug>-<yyyyMMdd-HHmmss>.json` / `.xml`. Saved through `IDialogService.SaveFileAsync` in the app.

### Command line

`yaapic-cli flow <workspace> --flow <name-or-id> [--environment name] [--reporter junit|json] [--output file]`, with the rules of ADR
0022: read-only run (no persistence, no history, nothing written in the workspace), `YAAPIC_VAR_<name>` overrides, English plain text,
`--help` and `--version`. `--flow` matches the flow id (GUID) or its name (ordinal, case-sensitive); several flows with that name is an
input error "Several flows are named '{0}'; use the id.". Validation errors are printed on stderr (one line each) and exit with code 3.
Exit codes are those of ADR 0022: 0 when the summary has no failure, 1 otherwise, 2 usage, 3 input or I/O, 4 unexpected, 130 canceled.

### Out of scope

Flows in monitors (ADR 0021 keeps running folders; a "monitor a flow" option is a follow-up), flows in load tests, iterations and data
files for flows, parallel branches, HTML reports, debugging (breakpoints, step by step). A flow node running another flow was added by
[ADR 0037](0037-sub-flows.md).
