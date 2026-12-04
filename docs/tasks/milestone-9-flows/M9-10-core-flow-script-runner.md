# M9-10: Core: flow script node runner

Status: todo
Platform: any
Depends on: M9-07, M9-08, M9-09

## Goal

Run the script of a `script` node once, as a post-response script over the node's input payload, with the same scopes, limits, console
redaction and `yaapic` API as a request script (ADR 0032, "Nodes", `script`).

## Design decisions

- Read first: ADR 0032, ADR 0009; `src/Yaapic.Core/Scripting/ScriptedRequestSender.cs` (how the post-response phase builds
  `ScriptHost`, `ScriptVariableOverlay`, `ScriptSendService`, `ScriptResponse`, `ScriptRequest`, redaction of console lines and test
  messages, `Changes`, `Locals` from M9-08), `ScriptHost.cs`, `ScriptEngineRegistry.cs`, `ScriptInvocation.cs`, `ScriptLimits.cs`,
  `src/Yaapic.Core/Runner/IRunScopeSource.cs`, `RunVariableState.cs`.
- `src/Yaapic.Core/Flows/FlowScriptRunner.cs` (public, sealed; constructor with the same collaborators `ScriptedRequestSender` uses to
  run scripts and send sub-requests, plus `IRunScopeSource`):
  `Task<FlowScriptOutcome> RunAsync(FlowNode node, FlowPayload input, RunVariableState state, IReadOnlyList<KeyValueEntry> flowVariables,
  bool persist, ScriptLimits? limits, CancellationToken ct)`.
  - Scopes: `scopeId = input.RequestId ?? Guid.Empty`; `state.Overlay(scopes.GetScopes(scopeId), new IterationDataRow(flowVariables))`;
    writable scopes from `scopes.GetWritableScopes(scopeId)`. `StaticRunScopeSource` and the app's `VariableScopeRunSource` must give the
    environment and globals (no collection) for `Guid.Empty`: check and fix them in this card if they do not.
  - Host: `ScriptRequest` is always a synthetic `GET` request named after the node with an empty URL (the payload does not keep the
    sent request; ADR 0032 accepts this); `ScriptResponse` from `input` when `StatusCode` is not null (status, headers, body), else none. `ScriptRunContext(0, 1, flowVariables, InRunner: false)`. Phase `PostResponse`, origin "Flow: {node
    name}". `yaapic.sendRequest` allowed with the sender's usual budget.
  - After the run: `state.Apply(changes)`; when `persist` and there are changes, `scopes.PersistAsync(scopeId, changes, ct)` and each
    error becomes a warning console line (same text as `RunStepExecutor`).
  - `FlowScriptOutcome(ScriptRunResult Run, IReadOnlyList<KeyValueEntry> Locals, IReadOnlyList<ConsoleEntry> Console,
    IReadOnlyList<TestResult> Tests, string? Error)`: `Error` is null when `Run.Status` is `Succeeded`, else the script error message or the
    status text (`RunStepExecutor.StatusText` wording: canceled, timed out, memory limit, unavailable, error).
- `yaapic.execution.skipRequest()` throws its usual post-response error (a script error); `setNextRequest` keeps its "outside the
  Runner" warning.

## Out of scope

Choosing the port and traversal (M9-11).

## Acceptance criteria

- [ ] Tests in `Yaapic.Core.Tests/Flows/FlowScriptRunnerTests.cs` with the fake engine of the scripted sender tests: the script sees the
  input response (status, a header, the body) and none when the input is empty; `{{flowVar}}` and `yaapic.variables.get` see a flow
  variable; a `set` returns it in `Locals`; an environment `set` is applied to the state and persisted only when `persist`; tests
  returned; a throwing script gives `Error`; a cancelled token gives the canceled text; console lines redact a secret value.
- [ ] If the scripting test project has engine-backed tests, one JavaScript and one Lua script node run through the real engines (skip
  rules of the milestone 3 tests).
- [ ] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(core): run flow script nodes`
