# M9-05: Domain: flow validator

Status: done
Platform: any
Depends on: M9-04

## Goal

Tell whether a flow can run and what looks wrong in it (ADR 0031, "Validation"), for the editor, the runner and the command line.

## Design decisions

- Read first: ADR 0031; `src/Yaapic.Domain/Mocks/MockServerValidator.cs`, `MockValidationIssue.cs` (shape and wording style).
- `src/Yaapic.Domain/Flows/FlowIssue.cs`: `FlowIssueSeverity` enum (`Error`, `Warning`) and
  `FlowIssue(FlowIssueSeverity Severity, string Code, Guid? NodeId, Guid? EdgeId)`; the text is built by the callers from `Code`
  (Domain has no strings catalogue; follow how `MockValidationIssue` is rendered).
- `src/Yaapic.Domain/Flows/FlowValidator.cs` (static): `IReadOnlyList<FlowIssue> Validate(FlowDefinition flow)`, errors first, then by
  node order. Codes (constants on a `FlowIssueCodes` static class):
  - errors: `noStart`, `severalStarts`, `tooManyNodes`, `tooManyEdges`, `edgeUnknownNode`, `edgeUnknownPort`, `edgeIntoStart`,
    `duplicateEdge`, `requestMissingId`, `scriptEmpty`, `forEachRange` (`MaxItems` outside 1 to 10 000), `forEachItemVariable`
    (empty or blank), `forEachSource` (unknown source), `delayRange`, `checkSource`, `checkOperator` (enabled checks only),
    `assignmentVariable` (empty), `assignmentSource`;
  - warnings: `unreachable` (not reachable from the start node following edges; only when there is exactly one start),
    `errorPortOpen` (a `request` or `script` node without an edge on `error`), `failPortOpen` (an `assert` node without an edge on
    `fail`).
  - `bool CanRun(IReadOnlyList<FlowIssue> issues)`: no error.
- Missing requests (a request id not in the tree) are not checked here: the view model and the command line add a `requestNotFound`
  warning themselves (the constant lives in `FlowIssueCodes`).
- `bool CanConnect(FlowDefinition flow, Guid from, string port, Guid to)`: the same edge rules as `Validate` (known nodes, output port of
  the source kind, target has an input, not a duplicate); self-loops allowed. Used by the canvas (M9-15).
- Strings (EN and FR) for every code are added by M9-16, which renders the issues.

## Out of scope

Rendering the issues (M9-16), running.

## Acceptance criteria

- [x] Tests in `Yaapic.Domain.Tests/Flows/FlowValidatorTests.cs`: a valid three-node flow has no issue; one test per error code; the
  three warnings; a cycle (condition `false` back to a request) gives no issue; disabled checks with an unknown operator give no issue;
  `CanConnect` for each rule and for a self-loop; 501 nodes gives `tooManyNodes`.
- [x] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(domain): validate flows`
