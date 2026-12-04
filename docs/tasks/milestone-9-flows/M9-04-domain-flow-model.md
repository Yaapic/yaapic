# M9-04: Domain: flow model

Status: todo
Platform: any
Depends on: M9-01, M9-02

## Goal

The immutable records of a flow (ADR 0031, "Model"): definition, nodes with their per-kind settings, edges, port names, value sources,
operators and limits.

## Design decisions

- Read first: ADR 0031; `src/Yaapic.Domain/Mocks/` (`MockServerDefinition` and `IsEquivalentTo`, `MockCondition`,
  `MockConditionOperators`, `MockConditionSources`, `MockConditionRules`), `src/Yaapic.Domain/Scripting/ScriptBlock.cs`,
  `src/Yaapic.Domain/Http/KeyValueEntry.cs`.
- `src/Yaapic.Domain/Flows/`:
  - `FlowNodeKind` enum: `Start`, `End`, `Request`, `Script`, `Condition`, `ForEach`, `Delay`, `SetVariable`, `Assert`.
  - `FlowNodeKinds` (static): `string ToFileName(FlowNodeKind)` (`start`, `end`, `request`, `script`, `condition`, `forEach`, `delay`,
    `setVariable`, `assert`) and `bool TryParse(string, out FlowNodeKind)` (ordinal).
  - `FlowPorts` (static): constants `In = "in"`, `Out = "out"`, `Error = "error"`, `True = "true"`, `False = "false"`, `Item = "item"`,
    `Done = "done"`, `Pass = "pass"`, `Fail = "fail"`; `IReadOnlyList<string> OutputsOf(FlowNodeKind kind)` (the table of ADR 0031, in
    that order); `bool HasInput(FlowNodeKind kind)` (all but `Start`).
  - `FlowValueSources` (static): `Status = "status"`, `Header = "header"`, `Body = "body"`, `Variable = "variable"`, `Text = "text"`,
    `All`.
  - `FlowOperators` (static): the seven `MockConditionOperators` values (reuse the constants) plus `GreaterThan = "greaterThan"`,
    `LessThan = "lessThan"`; `All`; `bool NeedsValue(string op)` (false for `exists` and `missing`).
  - `FlowMatch` enum: `All`, `Any`.
  - `FlowCheck(string Source, string Name, string Operator, string Value, bool Enabled = true, string Label = "")`.
  - `FlowAssignment(string Variable, string Source, string Name)`.
  - `FlowForEach(string Source, string Name, string ItemVariable = "item", int MaxItems = 1000)`.
  - `FlowNode(Guid Id, FlowNodeKind Kind, string Name, double X, double Y)` with `init` properties (defaults in brackets):
    `Guid? RequestId` (null), `ScriptBlock? Script` (null), `FlowMatch Match` (`All`), `IReadOnlyList<FlowCheck> Checks` (`[]`),
    `FlowForEach? ForEach` (null), `int DelayMs` (0), `IReadOnlyList<FlowAssignment> Assignments` (`[]`);
    `static FlowNode Create(FlowNodeKind kind, string name, double x, double y)` gives a new id and the kind's defaults (`Script`:
    `ScriptBlock.Empty`; `ForEach`: `new FlowForEach(FlowValueSources.Body, "")`; `Delay`: 1000; others none);
    `bool IsEquivalentTo(FlowNode other)` (lists compared item by item).
  - `FlowEdge(Guid Id, Guid From, string Port, Guid To)`.
  - `FlowDefinition(Guid Id, string Name, IReadOnlyList<KeyValueEntry> Variables, IReadOnlyList<FlowNode> Nodes,
    IReadOnlyList<FlowEdge> Edges)`; `static FlowDefinition Create(string name)` (new id, no variables, one `Start` node named "Start" at
    (40, 120), no edges); `bool IsEquivalentTo(FlowDefinition other)`; `FlowNode? FindNode(Guid id)`.
  - `FlowLimits` (static): `MaxNodes = 500`, `MaxEdges = 1000`, `MaxSteps = 10_000`, `MaxDelayMs = 60_000`, `MaxForEachItems = 10_000`,
    `DefaultForEachItems = 1000`, `Grid = 20`.
- Every public member documented; records only, no logic beyond the helpers above.

## Out of scope

Validation (M9-05), file format (M9-06), execution.

## Acceptance criteria

- [ ] Tests in `Yaapic.Domain.Tests/Flows/`: `OutputsOf` for each kind; `HasInput`; kind file names round trip and an unknown name fails;
  `FlowNode.Create` defaults per kind; `FlowDefinition.Create` (one start at (40, 120)); `IsEquivalentTo` true for copies and false when
  a check, an assignment, a position or an edge differs; `NeedsValue`.
- [ ] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(domain): add the flow model`
