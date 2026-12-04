# M9-91: Domain: sub-flow node and flow interface

Status: todo
Platform: any
Depends on: M9-90

## Goal

Extend the flow model (done in M9-04) with the `flow` node kind and the flow interface of ADR 0037 ("Model"), and the single-flow
validation rules of ADR 0037 ("Validation", first bullet) in the validator of M9-05.

## Design decisions

- Read first: ADR 0037; M9-04, M9-05; `src/Yaapic.Domain/Flows/` (`FlowNodeKind`, `FlowNodeKinds`, `FlowPorts`, `FlowNode`,
  `FlowDefinition`, `FlowAssignment`, `FlowLimits`, `FlowValidator`, `FlowIssueCodes`).
- `FlowNodeKind.Flow` appended last (no renumbering); `FlowNodeKinds` file name `flow`; `FlowPorts.OutputsOf(Flow)` = `out`, `error`;
  `HasInput(Flow)` true.
- New records (one file each, XML docs): `FlowInput(string Name, string? Default)` (null default = required; `bool IsRequired`),
  `FlowOutput(string Name)`, `FlowOutputMapping(string Output, string Variable)`.
- `FlowNode` gains `init` properties `Guid? FlowId` (null), `IReadOnlyList<FlowAssignment> Inputs` (`[]`; `Variable` = the called
  flow's input name), `IReadOnlyList<FlowOutputMapping> Outputs` (`[]`); `IsEquivalentTo` compares them (lists item by item).
  `FlowNode.Create(Flow, ...)` has no extra default.
- `FlowDefinition` gains `init` properties `IReadOnlyList<FlowInput> Inputs` (`[]`) and `IReadOnlyList<FlowOutput> Outputs` (`[]`),
  compared by `IsEquivalentTo`. The positional constructor does not change (existing callers compile untouched).
- `FlowLimits.MaxSubFlowDepth = 8`.
- `FlowValidator.Validate` adds: `subFlowMissingId` (error, a `flow` node with a null `FlowId`); `interfaceName` (error, `NodeId` null:
  a blank name, a name with leading/trailing white space, or a duplicate (ordinal) within `Inputs` or within `Outputs`); the
  `assignmentVariable` and `assignmentSource` rules applied to a `flow` node's `Inputs` rows; `errorPortOpen` also for `flow` nodes.
  `CanConnect` needs no change (it reads `OutputsOf`).
- `FlowIssueCodes` gains every code of ADR 0037 now (`subFlowMissingId`, `interfaceName`, `flowNotFound`, `subFlowCycle`,
  `subFlowInvalid`, `subFlowInputMissing`, `subFlowInputUnknown`, `subFlowOutputUnknown`), documented; M9-92 uses the cross-flow
  ones.

## Out of scope

Cross-flow validation (M9-92), the file format (M9-93), running.

## Acceptance criteria

- [ ] Tests in `Yaapic.Domain.Tests/Flows/`: `OutputsOf(Flow)` and `HasInput(Flow)`; `flow` file name round trip; `FlowInput.IsRequired`;
  `IsEquivalentTo` false when `FlowId`, an input mapping, an output mapping, a flow input default (null vs empty) or a flow output
  differs; `Validate`: `subFlowMissingId`, `interfaceName` (blank, padded, duplicate input, duplicate output), an input row with an
  empty variable and with an unknown source, `errorPortOpen` on a `flow` node; a valid flow with a `flow` node has no issue.
- [ ] Existing M9-04/M9-05 tests unchanged and green; architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(domain): add the sub-flow node and the flow interface`
