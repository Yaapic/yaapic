# M9-07: Core: flow payload, value reading and checks

Status: done
Platform: any
Depends on: M9-04

## Goal

What an edge carries (`FlowPayload`) and the pure helpers every logic node uses: read a value source from a payload and the variables,
evaluate a check, list the items of a for-each source (ADR 0031 "Value sources", ADR 0032 "Payload", "Nodes").

## Design decisions

- Read first: ADR 0031, ADR 0032; `src/Yaapic.Core/Mocks/MockConditionEvaluator.cs`, `MockBodyPathResolver.cs`
  (`TryResolve`, `ToConditionText`), `src/Yaapic.Domain/Mocks/MockBodyPath.cs`, `MockConditionRules.cs` (regex options and timeout);
  `src/Yaapic.Core/Variables/VariableResolver.cs`, `CompositeVariableSource.cs`, and how `ScriptedRequestSender` builds an
  `IVariableSource` from `VariableScopes`.
- `src/Yaapic.Core/Flows/FlowPayload.cs`: `sealed record FlowPayload(int? StatusCode, IReadOnlyList<KeyValueEntry> Headers, string? Body,
  Guid? RequestId, string? Error)`; `static FlowPayload Empty`; `JsonElement? Json` (parsed once on first use with `JsonDocument.Parse`
  and cached; `null` when `Body` is null, empty or not JSON; the document is kept for the payload's lifetime, so the record holds it in
  a private lazy field excluded from equality); `static FlowPayload FromItem(JsonElement item, FlowPayload input)` (body = the item's raw
  JSON text, other members from `input`, status and headers cleared).
- `src/Yaapic.Core/Flows/FlowValueReader.cs` (static):
  - `IReadOnlyList<string> Read(string source, string name, FlowPayload payload, IVariableSource variables)`:
    `status` -> the status code as invariant text, or none; `header` -> every header value whose name matches (ordinal ignoring case);
    `body` with an empty name -> the body text, or none; `body` with a path -> the resolved node as `MockBodyPathResolver.ToConditionText`,
    or none when the body is not JSON, the path does not parse or does not resolve; `variable` -> the resolved value of `{{name}}` when
    the variable exists, or none; `text` -> `VariableResolver.Resolve(name, variables).Text` (always one value); unknown source -> none.
  - `bool IsMet(FlowCheck check, FlowPayload payload, IVariableSource variables, out string actual)`: reads the values, resolves
    `check.Value` as a template, applies the operator like `MockConditionEvaluator.IsMet` (same regex rules), plus `greaterThan` /
    `lessThan` (both sides `double.TryParse` with `NumberStyles.Float`, `CultureInfo.InvariantCulture`; any value that parses and
    compares true matches; none parses -> not met). `actual` is the first value read, or "(none)" for the assertion message.
  - `bool Matches(FlowMatch match, IReadOnlyList<FlowCheck> checks, FlowPayload payload, IVariableSource variables)`: enabled checks
    only; `All` -> every one met; `Any` -> at least one met; none enabled -> true.
  - `string CheckLabel(FlowCheck check)`: `check.Label` when not blank, else "{source} {name} {operator} {value}" with empty parts
    removed and single spaces.
  - `bool TryListItems(FlowForEach forEach, FlowPayload payload, IVariableSource variables, out IReadOnlyList<JsonElement> items)`: the
    source must give a JSON array: for `body` the resolved node itself, for `variable`/`text` the value parsed as JSON; the first
    `MaxItems` elements are returned; anything else returns false.
- Values are never logged here (they may hold tokens); callers decide what reaches the console.

## Out of scope

Running nodes (M9-11), scripts.

## Acceptance criteria

- [x] Tests in `Yaapic.Core.Tests/Flows/`: every source (status present and missing, header case and several values, body whole, body
  path to a string, number, object and array, invalid JSON, unknown path, variable present and missing, text template with two
  variables); every operator met and not met, regex timeout gives not met, `greaterThan`/`lessThan` with integers, decimals, `1e3` and
  non-numbers; `Matches` with `All`, `Any`, none enabled and a disabled failing check; `CheckLabel` generated and custom; `TryListItems`
  for an array (cut at `MaxItems`), an empty array, an object, a non-JSON variable; `FromItem` keeps `RequestId`; `Json` parsed once.
- [x] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(core): read flow values and evaluate checks`
