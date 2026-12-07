# M9-94: Core: run sub-flows

Status: done
Platform: any
Depends on: M9-92

## Goal

Execute `flow` nodes in the flow runner of M9-11: a nested traversal with its own flow-variable scope, inputs in, outputs out, the
shared step guard, the depth limit, and nested step results (ADR 0037, "Execution", "Results and reports" first three bullets).

## Design decisions

- Read first: ADR 0037; M9-09, M9-11; `src/Yaapic.Core/Flows/FlowRunner.cs`, `FlowRunOptions.cs`, `FlowStepResult.cs`,
  `FlowRunProgress.cs`, `FlowRunResult.cs`, `FlowValueReader.cs`, `IFlowRequestResolver.cs`.
- Port `src/Yaapic.Core/Flows/IFlowResolver.cs`: `FlowDefinition? Find(Guid flowId)`; `ListFlowResolver(IEnumerable<FlowDefinition>)`
  (dictionary by id, built once).
- `FlowRunOptions` gains `IFlowResolver? Flows = null` (null: every called flow is missing). The `FlowRunner` constructor does not
  change, so the compositions compile untouched; callers pass the resolver per run (M9-96, M9-98).
- Results (additive, existing constructors unchanged): `FlowStepResult` gains `init` properties `int? ParentIndex`, `int Depth`,
  `Guid? CalledFlowId`, `string? CalledFlowName`; `FlowRunProgress` gains a trailing `int Depth = 0`. `FlowRunSummary` needs no change
  (it already counts the flat list).
- `RunAsync`: the root must also pass `FlowValidator.ValidateCalls(flow, resolver flows)`; an error throws `ArgumentException` with its
  code, as today. (`ListFlowResolver` exposes its flows for this; with no resolver, an empty list.)
- Restructure `Run` so a nested run shares one context (state, options, ct, progress, **one step counter and one flat step list**) and
  owns its stack, its flow variables, its flow, its depth and its parent index:
  - Step indexes: taken from the shared counter when a node **starts**; non-`flow` steps are unchanged in practice. The step guard
    checks the shared counter. Steps are inserted into the shared list in index order (the `flow` step lands before its nested steps).
  - `Flow` node: depth + 1 > `FlowLimits.MaxSubFlowDepth` -> `Error` "Sub-flows are nested more than 8 levels deep."; `Find` null ->
    `Error` `Strings.FlowSubFlowMissing(node.Name)`; `Validate(child)` has an error -> `Error` `Strings.FlowSubFlowInvalid(child.Name)`.
    Otherwise: child variables = its enabled `variables`, then each declared input in order: the first value of its mapping row
    (`FlowValueReader.Read` on the node's input payload and the caller's source), else its default, else no value and the console
    warning `Strings.FlowInputNoValue(input, child.Name)`. Run the child from its `start` (empty payload) at depth + 1 with
    `ParentIndex` = this step's index. Child `end` ends the child only and records its input payload.
  - Child `Completed`: copy each declared output found in the child variables to the caller variable of its mapping row (default
    the output's name; empty `Variable`: skipped); a missing one adds `Strings.FlowOutputNotSet(output, child.Name)` to the step's
    console. Port `out` with the child's `end` input payload (or the node's input when the child ended by an empty stack); outcome
    `Failed` when a nested step is `Failed` or `Error`, else `Passed`. Child `Failed`: outcome `Error`, port `error`, error = the
    child's error, payload = input with that error, no output copied. Child `Canceled` or step guard: the whole run ends with that
    status (not routed).
  - The `flow` step has `CalledFlowId`/`CalledFlowName`; nested steps have `ParentIndex` and `Depth`. Progress carries the depth.
  - `VariableNames` of the result are the root's.
- Strings (EN and FR), keys under `flow.`: `subFlowMissing` "The flow of node '{0}' no longer exists." / "Le flux du nœud « {0} »
  n'existe plus."; `subFlowInvalid` "The flow '{0}' cannot run: it has errors." / "Le flux « {0} » ne peut pas s'exécuter : il contient
  des erreurs."; `subFlowDepth` "Sub-flows are nested more than 8 levels deep." / "Les sous-flux sont imbriqués sur plus de 8
  niveaux."; `inputNoValue` "No value for input '{0}' of flow '{1}'." / "Aucune valeur pour l'entrée « {0} » du flux « {1} ».";
  `outputNotSet` "Output '{0}' of flow '{1}' was not set." / "La sortie « {0} » du flux « {1} » n'a pas été définie.". Regenerate
  `Strings.g.cs`.

## Out of scope

Reports (M9-95), the command line (M9-96), UI.

## Acceptance criteria

- [x] Tests in `Yaapic.Core.Tests/Flows/FlowRunnerSubFlowTests.cs` (fake sender, `FakeTimeProvider`): a child request sees a mapped
  input in its URL and the input default when unmapped; the child does not see a caller flow variable that is not mapped; a declared
  output is copied (same name and renamed), an undeclared child variable is not, an unset output warns; the child's `end` does not end
  the caller (the node after the `flow` node runs) and its input payload reaches `out`; a nested assert failure makes the `flow` step
  `Failed` on `out`; an unrouted child error routes the `flow` node to `error`, and unrouted at the caller fails the run with the
  nested message; missing flow, invalid child and depth 9 (a chain of nine flows) are node errors; a self-call throws
  `ArgumentException` (`subFlowCycle`); the step guard counts nested steps (a child loop stops the whole run); cancel inside the child
  gives `Canceled` with the earlier steps; step indexes are in start order with `ParentIndex`/`Depth` set, and the list is sorted;
  progress depth; a flow without `flow` nodes gives the same results as before (existing tests green).
- [x] Localization tests green; architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(core): run sub-flows`
