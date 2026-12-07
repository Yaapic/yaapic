# M9-92: Domain: sub-flow validation across flows

Status: done
Platform: any
Depends on: M9-91

## Goal

Check the `flow` nodes of a flow against the other flows of the workspace: missing flows, cycles, invalid called flows and input/output
mappings (ADR 0037, "Validation", `ValidateCalls`).

## Design decisions

- Read first: ADR 0037; M9-05, M9-91; `src/Yaapic.Domain/Flows/FlowValidator.cs`.
- `FlowValidator.ValidateCalls(FlowDefinition flow, IReadOnlyList<FlowDefinition> flows)` (static, pure): `flows` are the workspace
  flows; an entry with `flow.Id` is replaced by `flow` (its unsaved edits count). Issues ordered errors first, then by node order; each
  carries the calling node's id. For each `flow` node of `flow` with a `FlowId`:
  - `flowNotFound` (error): no flow with that id;
  - `subFlowCycle` (error): the called flow is `flow` itself, or a depth-first walk of `flow` nodes from the called flow (visited set,
    so a cycle not involving `flow` terminates) reaches `flow.Id`;
  - `subFlowInvalid` (error): `Validate(called)` has an error;
  - `subFlowInputMissing` (error): a required input (`Default` null) of the called flow has no row in `node.Inputs`;
  - `subFlowInputUnknown` (warning): a row of `node.Inputs` names no declared input;
  - `subFlowOutputUnknown` (warning): a row of `node.Outputs` names no declared output.
  A cycle between two flows that `flow` only reaches (B -> C -> B) is not reported on `flow`: it is reported when B or C is
  validated, and the runtime depth limit (M9-94) stops a run that enters it.
- `CanRun` is unchanged; callers combine `Validate(flow)` and `ValidateCalls(flow, flows)`.

## Out of scope

Rendering the codes (M9-97), the command line (M9-96), running (M9-94).

## Acceptance criteria

- [x] Tests in `Yaapic.Domain.Tests/Flows/FlowValidatorCallsTests.cs`: no `flow` node -> no issue; a valid call with every required
  input mapped -> no issue; `flowNotFound`; self-call and an A -> B -> A cycle give `subFlowCycle` on A's node; an unsaved edit of
  `flow` that removes the cycle clears it (the saved copy in `flows` is ignored); B -> C -> B reached from A terminates without an
  issue on A; `subFlowInvalid` (called flow without start); `subFlowInputMissing`; an input with a default needs no row; both unknown
  mapping warnings.
- [x] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(domain): validate sub-flow calls across flows`
