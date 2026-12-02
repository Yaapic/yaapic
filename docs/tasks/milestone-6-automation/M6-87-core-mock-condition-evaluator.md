# M6-87: Core: mock condition evaluator and conditional route matching

Status: done
Platform: any
Depends on: M6-85

## Goal

Evaluate route conditions against a request and make the route matcher honour them (ADR 0028, "Selection", "Values of a source",
"Operators over the values", "Regex").

## Design decisions

- Read first: ADR 0028, M6-29, M6-85, `src/Yaapic.Core/Mocks/MockRouteMatcher.cs`, `MockHttpRequest.cs` (`QueryValues`, `Header`),
  `MockResponder.cs` (the only production caller of `Match`), `MockTemplate.cs` (how the body is decoded as UTF-8).
- `src/Yaapic.Core/Mocks/MockRequestBody.cs` (public sealed, `IDisposable`): built from `byte[]`; `string? Text` (UTF-8 decode with
  replacement, null for an empty body); `JsonElement? Root` parsed lazily **once** with `JsonDocument.Parse` (default options;
  `JsonException` or an empty body gives null); `Dispose` disposes the document.
- `src/Yaapic.Core/Mocks/MockBodyPathResolver.cs` (static): `static bool TryResolve(JsonElement root, IReadOnlyList<MockBodyPathSegment>
  segments, out JsonElement value)`: a property segment needs an object and `TryGetProperty` (ordinal); an index segment needs an array
  and an index below `GetArrayLength()`. `static string ToConditionText(JsonElement e)`: `String` -> `GetString()`, `Number`, `True`,
  `False`, `Null` -> `GetRawText()`, `Object`/`Array` -> compact JSON (re-write with `Utf8JsonWriter`, `Indented = false`).
- `src/Yaapic.Core/Mocks/MockConditionEvaluator.cs` (static):
  - `static IReadOnlyList<string> Values(MockCondition c, MockHttpRequest request, IReadOnlyDictionary<string, string> parameters,
    MockRequestBody body)` per ADR 0028: `query` = values of `request.QueryValues` whose key equals `Name` (ordinal); `header` = values of
    `request.Headers` whose key equals `Name` ignoring case; `param` = `parameters[Name]` when present; `body` with an empty `Name` =
    `body.Text` when not null; `body` with a path = `MockBodyPath.TryParse`, then `body.Root` and `TryResolve`, then `ToConditionText`
    (any failure gives no value).
  - `static bool IsMet(MockCondition c, MockHttpRequest request, IReadOnlyDictionary<string, string> parameters, MockRequestBody body)`:
    `exists` = values not empty; `missing` = empty; `equals` = any `string.Equals(v, Value, Ordinal)`; `contains` = any
    `v.Contains(Value, Ordinal)`; `regex` = any `Regex.IsMatch(v, Value, MockConditionRules.Options, MockConditionRules.RegexTimeout)`
    (the static overload uses the framework regex cache; catch `RegexMatchTimeoutException` and `ArgumentException` per value as
    "no match"); `notEquals` = !equals; `notContains` = !contains; an unknown source or operator is not met.
  - `static bool AllMet(IReadOnlyList<MockCondition> conditions, ...same args...)`: every **enabled** condition is met (true when none).
- `MockRouteMatcher`:
  - `static IReadOnlyList<MockMatch> MatchPath(IReadOnlyList<MockRoute> routes, string method, string path)`: every enabled route whose
    method and path match (the current loop, unchanged rules), in list order.
  - `static MockMatch? Match(IReadOnlyList<MockRoute> routes, MockHttpRequest request)`: the first of `MatchPath(routes,
    request.Method, request.Path)` whose `AllMet` holds, with one `MockRequestBody` per call (`using`).
  - Remove the old `Match(routes, method, path)`; update its callers: `MockResponder.Respond` calls `Match(server.Routes, request)`;
    the existing matcher tests build their request with `MockHttpRequest.Parse(method, path, [], [], "HTTP/1.1")` (a small test helper)
    and keep their assertions.

## Out of scope

Selection headers and the 404 hint (M6-88), file format (M6-86), UI.

## Acceptance criteria

- [x] Tests in `Yaapic.Core.Tests/Mocks/MockConditionEvaluatorTests.cs`: each operator on each source; header name case-insensitive,
  value case-sensitive; repeated query keys and repeated headers (any value matches; `notEquals` false when one value equals); a query key
  without `=`; `+` and `%20` decoded; `param` captured by `:id` and `*`; body text (empty name) on a non-JSON body; JSON paths to a string,
  number (`1.50` stays `1.50`), `true`, `null`, object (compact text), array index, missing property, index out of range; invalid JSON and
  empty body give no value (`missing` met, `notEquals` met, `equals` not met); a catastrophic pattern `^(a+)+$` on 30 `a` plus `!`
  returns false within 1 s instead of hanging; disabled conditions ignored; `AllMet` with none is true.
- [x] `MockRouteMatcherTests`: existing cases still pass through the new signature; the auth scenario (conditional 200 route before an
  unconditional 403 route: right token -> first route, wrong or missing token -> second); a route whose conditions fail falls through
  to the next; `MatchPath` lists every candidate in order; `MockRequestBody.Root` returns the same document on a second read.
- [x] Architecture tests green, 0 warnings, XML docs, all tests green; no IL2xxx/IL3xxx in the build.

## Suggested commit message

`feat(core): evaluate mock route conditions`
