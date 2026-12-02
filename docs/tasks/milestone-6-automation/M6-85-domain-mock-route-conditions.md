# M6-85: Domain: mock route conditions and their validation

Status: done
Platform: any
Depends on: M6-84

## Goal

The condition model of ADR 0028 on `MockRoute`, the JSON path parser and the validation rules, in the Domain.

## Design decisions

- Read first: ADR 0028 ("Model", "Sources", "Operators", "JSON path syntax", "Regex", "Validation"), M6-27,
  `src/Yaapic.Domain/Mocks/MockRoute.cs`, `MockMethods.cs`, `MockIssue.cs`, `MockServerValidator.cs` (the `IsToken` rule to reuse).
- `src/Yaapic.Domain/Mocks/MockCondition.cs`: `public sealed record MockCondition(string Source, string Name, string Operator,
  string Value, bool Enabled = true)`. Source and operator stay strings (like `MockRoute.Method`) so an unknown file value round-trips
  and is reported by the validator instead of being lost.
- `src/Yaapic.Domain/Mocks/MockConditionSources.cs` (static): `Query = "query"`, `Header = "header"`, `Body = "body"`,
  `Param = "param"`, `IReadOnlyList<string> All` in that order.
- `src/Yaapic.Domain/Mocks/MockConditionOperators.cs` (static): `Equal = "equals"`, `NotEqual = "notEquals"`, `Contains = "contains"`,
  `NotContains = "notContains"`, `Matches = "regex"`, `Exists = "exists"`, `Missing = "missing"`, `All` in that order, and
  `static bool UsesValue(string op)` (false for `exists` and `missing`). Do not name a constant `Equals` or `Regex` (CS0108 hides
  `object.Equals`; `Regex` clashes with the type).
- `src/Yaapic.Domain/Mocks/MockConditionRules.cs` (static): `RegexOptions Options = RegexOptions.CultureInvariant`,
  `TimeSpan RegexTimeout = TimeSpan.FromMilliseconds(100)`, `static bool TryValidateRegex(string pattern, out string? error)`
  (constructs `new Regex(pattern, Options, RegexTimeout)`; catches `ArgumentException` and returns its `Message`). The Core evaluator
  (M6-87) and the view model (M6-89) use these, so options and timeout live in one place.
- `src/Yaapic.Domain/Mocks/MockBodyPath.cs`: `public readonly record struct MockBodyPathSegment(string? Property, int Index)`
  (`Property` null means an array index) and `static bool TryParse(string path, out IReadOnlyList<MockBodyPathSegment> segments)`
  implementing the ADR syntax with a single left-to-right pass (no regex): optional leading `$`; then `.name` (or a bare `name` first;
  a name runs until `.`, `[` or the end and is not empty), `['name']`/`["name"]` (the name may be empty, contain dots, not the quote
  used), `[n]` (ASCII digits only, fits in `int`). `$` alone and `""` parse to zero segments (the caller decides what an empty name
  means). Never throws.
- `MockRoute`: add `public IReadOnlyList<MockCondition> Conditions { get; init; } = [];` as an init property (not a positional
  parameter, so every existing `new MockRoute(...)` keeps compiling); `IsEquivalentTo` also compares `Conditions.SequenceEqual`.
  `Create` keeps no condition.
- `MockIssue`: append `RouteConditionInvalid` and `RouteConditionRegexInvalid` (append only; existing values keep their order).
- `MockServerValidator.Validate`, per route, for each **enabled** condition (at most one issue of each kind per route):
  - `RouteConditionInvalid` when the source is not in `MockConditionSources.All` or the operator not in `MockConditionOperators.All`
    (ordinal); or the source is `query`/`header`/`param` and `Name` is blank; or the source is `header` and `Name` is not an HTTP token;
    or the source is `body`, `Name` is not empty and `MockBodyPath.TryParse` fails;
  - `RouteConditionRegexInvalid` when the operator is `regex` and `TryValidateRegex(Value)` fails.

## Out of scope

The YAML file (M6-86), evaluation (M6-87), UI strings (M6-89).

## Acceptance criteria

- [x] Tests in `Yaapic.Domain.Tests/Mocks/`: `MockBodyPath` valid cases (`user.id`, `$.items[0].sku`, `['a.b']`, `["it's"]`, `$`, `""`,
  `a[0][1]`, `$.a`, `a`) with their segments, invalid cases (`a..b`, `a.`, `.a` (a leading dot needs `$`), `a[`, `a[x]`, `a[-1]`,
  `a['b]`, `[99999999999]`); `TryValidateRegex` (`^Bearer \S+$` ok, `(` fails with a message);
  each new issue with the route id; disabled conditions not checked; a route with valid conditions of every source and operator has no
  issue; `IsEquivalentTo` sees a changed condition; `UsesValue`.
- [x] Architecture tests green (Domain depends on no project), 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(domain): add mock route conditions`
