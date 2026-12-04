# M9-11: Core: flow runner

Status: todo
Platform: any
Depends on: M9-05, M9-07, M9-09, M9-10

## Goal

Run a flow: traverse the graph from its start node, execute each node, carry payloads along edges, keep flow variables, bound loops,
honour cancellation, and return a `FlowRunResult` (ADR 0032, "Traversal", "Nodes", "Variables").

## Design decisions

- Read first: ADR 0032; `src/Yaapic.Core/Runner/CollectionRunner.cs` (loop, delay through `TimeProvider`, cancellation, progress),
  `RunStepExecutor.cs`, `RunVariableState.cs`, `RunPlanBuilder.cs` (`ListRequests`, folder paths), M9-07, M9-09, M9-10.
- `src/Yaapic.Core/Flows/IFlowRequestResolver.cs`: `RunItem? Find(Guid requestId)`.
  `TreeFlowRequestResolver(IReadOnlyList<CollectionNode> roots)`: indexes every request of every root with `RunPlanBuilder.ListRequests`
  (path = folder path from the collection), unfiled requests included with an empty path if the tree exposes them; built once.
- `src/Yaapic.Core/Flows/FlowRunOptions.cs`: `sealed record FlowRunOptions(bool PersistVariables = true, ScriptLimits? Limits = null)`.
- `src/Yaapic.Core/Flows/FlowRunner.cs`: `public sealed class FlowRunner(RunStepExecutor step, FlowScriptRunner scripts,
  IFlowRequestResolver requests, TimeProvider time)`;
  `Task<FlowRunResult> RunAsync(FlowDefinition flow, FlowRunOptions options, IProgress<FlowRunProgress>? progress, CancellationToken ct)`:
  - `FlowValidator.Validate`; any error -> `ArgumentException` with the first error code (callers validate first and show the issues).
  - Flow variables: a mutable ordered list seeded with the enabled `flow.Variables`; one `RunVariableState` per run. An
    `IVariableSource` for value reading is built from `state.Overlay(scopes for the payload's request, flowVariables)` exactly as M9-10
    does (expose a small internal helper shared with `FlowScriptRunner` rather than duplicating it).
  - Work stack of `(FlowNode Node, FlowPayload Input)` items and `ForEachFrame(FlowNode Node, FlowPayload Input,
    IReadOnlyList<JsonElement> Items, int Next)`. Targets of a port: edges with `From == node.Id && Port == port` in file order, pushed
    in reverse. Steps counted per executed node; the 10 001st stops the run (`Failed`, `Strings.FlowStepGuard`).
  - Per kind:
    - Every executed node, `start` and `end` included, gets a step result (the canvas marks it).
    - `Start`: step `Passed`, port `out`, payload empty.
    - `End`: step `Passed`, then the run ends `Completed`.
    - `Request`: `requests.Find(id)`; missing -> `Error` with `Strings.FlowRequestMissing(node.Name)`. Else
      `step.ExecuteAsync(item, state, new ScriptRunContext(0, 1, flowVariables, false), options.PersistVariables, options.Limits, ct)`;
      copy `executed.Report.Locals` into the flow variables; outcome `FlowStepOutcomes.From(result.Outcome)`; `Error` -> port `error`
      with `FlowPayload(null, [], null, id, error)`; otherwise port `out` with the response (`StatusCode`, headers, body text of
      `Report.Report?.Result.Response`) and `RequestId = id`. Step `Request` = the `RunRequestResult`, tests and console from it.
    - `Script`: `scripts.RunAsync`; copy `Locals`; `Error` null -> `out` (outcome from tests), else `error` (outcome `Error`).
    - `Condition`: `FlowValueReader.Matches` -> `true`/`false`, outcome `Passed`.
    - `Assert`: one `TestResult` per enabled check (name `CheckLabel`, failed message `Strings.FlowAssertFailed(operator, value,
      actual)`), all passed -> `pass` (`Passed`) else `fail` (`Failed`).
    - `SetVariable`: for each assignment, the first value read sets the flow variable; none -> remove it and add the warning console line
      `Strings.FlowVariableCleared(name)`; port `out`.
    - `Delay`: `Task.Delay(TimeSpan.FromMilliseconds(DelayMs), time, ct)`; cancelled -> run `Canceled`.
    - `ForEach`: `FlowValueReader.TryListItems`; false -> `Error` with `Strings.FlowForEachNotArray`; else step `Passed` (port `item`, or
      `done` when empty) and push a frame. Popping a frame with `Next < Items.Count`: set `itemVariable` (string items unquoted, others
      `GetRawText()` compacted) and `{itemVariable}Index`, push the frame with `Next + 1`, then the `item` targets with
      `FlowPayload.FromItem`. Otherwise push the `done` targets with the frame's input.
  - An `Error` outcome whose node has no edge on `error`: stop, status `Failed`, `Strings.FlowNodeFailed(node.Name, error)`.
  - Cancellation at any await or a step reporting `IsCanceled`: stop, status `Canceled`, keep the steps done; never throws.
  - Progress: `new FlowRunProgress(null, node.Id, count)` before a node, `new FlowRunProgress(step, null, count)` after.
  - Duration per step and for the run through `time.GetTimestamp()`/`GetElapsedTime`.
  - Result: `VariableNames` = the final flow variable names.
- Strings (EN and FR), keys under `flow.`:
  - `flow.stepGuard` "The flow was stopped: more than 10000 steps (loop?)" / "Le flux a été arrêté : plus de 10000 étapes (boucle ?)";
  - `flow.nodeFailed` "Node '{0}' failed: {1}" / "Le nœud « {0} » a échoué : {1}";
  - `flow.requestMissing` "The request of node '{0}' no longer exists." / "La requête du nœud « {0} » n'existe plus.";
  - `flow.forEachNotArray` "The for-each source is not a JSON array." / "La source de la boucle n'est pas un tableau JSON.";
  - `flow.assertFailed` "expected {0} {1}, got {2}" / "attendu {0} {1}, obtenu {2}";
  - `flow.variableCleared` "No value for '{0}': the variable was cleared." / "Aucune valeur pour « {0} » : la variable a été effacée.".
  Regenerate `Strings.g.cs` as in `docs/personalization.md`.

## Out of scope

Reports (M9-12), UI, command line.

## Acceptance criteria

- [ ] Tests in `Yaapic.Core.Tests/Flows/FlowRunnerTests.cs` with a fake sender (as the `CollectionRunner` tests) and `FakeTimeProvider`:
  start -> request -> assert (pass and fail paths); a request error routed to `error`, and unrouted (run `Failed`, message); a condition
  branching on status; fan-out runs targets in file order; a node reached twice runs twice; `forEach` over 3 items runs the item branch 3
  times in order with `item`/`itemIndex` set, then `done` once; nested `forEach`; empty array goes to `done`; non-array source errors;
  `setVariable` then `{{var}}` in the next request's URL (seen by the fake sender); a missing value clears with the warning; a request
  script's local `set` becomes a flow variable; `end` stops pending branches; a cycle hits the step guard; delay waits on the fake clock
  and cancels; cancel during a request gives `Canceled` with the earlier steps; a missing request; a protocol request is `Skipped`;
  progress reports start and end of each node; validation error throws `ArgumentException`.
- [ ] Localization tests green; architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(core): run flows`
