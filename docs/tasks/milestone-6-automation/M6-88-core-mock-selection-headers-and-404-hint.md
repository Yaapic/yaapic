# M6-88: Core: Postman selection headers and the unmet-conditions 404

Status: todo
Platform: any
Depends on: M6-87

## Goal

Let a client pick a route with `x-mock-response-name` / `x-mock-response-code`, and tell the user which routes failed on their
conditions when nothing matched (ADR 0028, "Selection headers", "No match").

## Design decisions

- Read first: ADR 0028, M6-30, M6-87, `src/Yaapic.Core/Mocks/MockRouteMatcher.cs`, `MockResponder.cs`, `MockServerService.cs` (the
  handler that logs `RouteName`).
- `src/Yaapic.Core/Mocks/MockSelection.cs`: `public sealed record MockSelection(MockMatch? Match, IReadOnlyList<string> UnmetRouteNames)`.
- `MockRouteMatcher.Select(IReadOnlyList<MockRoute> routes, MockHttpRequest request)` -> `MockSelection`:
  1. `candidates = MatchPath(routes, request.Method, request.Path)`;
  2. `request.Header("x-mock-response-name")` trimmed and not empty: the first candidate whose `Name.Trim()` equals it ignoring case
     wins, conditions not evaluated;
  3. else `request.Header("x-mock-response-code")` parsing as an `int` (invariant culture, trimmed): the first candidate whose `Status`
     equals it wins, conditions not evaluated;
  4. else (or when 2 and 3 selected nothing) the first candidate whose enabled conditions are all met (`MockConditionEvaluator.AllMet`,
     one `MockRequestBody` per call);
  5. no winner: `UnmetRouteNames` = the names of the candidates, in order (they matched method and path, so they failed on conditions);
     empty when there was no candidate. With a winner, `UnmetRouteNames` is empty.
  `Match(routes, request)` becomes `Select(routes, request).Match` (keep it: tests and readers use it).
- `MockResponder.Respond`: use `Select`. The CORS preflight rule is unchanged (it applies when `Match` is null). The 404 body:
  unchanged when `UnmetRouteNames` is empty; otherwise `{"error":"No mock route matches {METHOD} {path}","unmetConditions":[...]}`
  with each name JSON-escaped with the existing `Escape`. `MockResult.RouteName` stays the winner's name (null otherwise), so the
  service log needs no change; verify it with a service test rather than editing `MockServerService`.

## Out of scope

UI, file format.

## Acceptance criteria

- [ ] Tests in `Yaapic.Core.Tests/Mocks/`: `x-mock-response-name` picks a later route by name (case and spaces ignored) even when its
  conditions fail; an unknown name falls back to normal selection; `x-mock-response-code: 403` picks the first 403 candidate;
  a non-numeric code is ignored; name wins over code; selection never picks a route whose method or path does not match or that is
  disabled; the 404 body without candidates is byte-identical to today's; the 404 body with two failing candidates lists both names in
  order (one needing JSON escaping); preflight still answered when the only `OPTIONS` route has unmet conditions; a
  `MockServerServiceTests` case logs the selected route name and "no match" (null) for the unmet case.
- [ ] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(core): select mock routes by header and explain unmet conditions`
