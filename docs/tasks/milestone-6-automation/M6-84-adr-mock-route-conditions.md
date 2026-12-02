# M6-84: ADR 0028: conditional matching for mock routes

Status: todo
Platform: any
Depends on: M6-34

## Goal

Record the product request of 2026-12-02 ("a mock route should be able to answer 200 when the `Authorization` bearer is right
and 403 otherwise, or depend on a query parameter; match on the query string, the headers and the JSON body, with equality and
regex, as flexibly as Postman mock servers") as ADR 0028, the reference for cards M6-85 to M6-93, and point ADR 0020 at it.
Docs only. The decisions below are final.

## Design decisions (to record in the ADR)

- Read first: ADR 0020 (sections "File", "Matching", "No match", "Log", "Out of scope"), `docs/adr/README.md` (format: status,
  options considered, Native AOT risks, decision), M6-75 (how a follow-up ADR amends an earlier one).
- `docs/adr/0028-mock-route-conditions.md`, status `Accepted`, "See also" ADR 0020. Sections:
  - **Context**: since ADR 0020 a route matches on method and path only, so one endpoint can answer only one way. Postman mock
    servers match query parameters, headers and the body of saved examples, and pick an example with the `x-mock-response-name`
    / `x-mock-response-code` request headers. Users want "200 with the right bearer token, else 403" and query-dependent answers.
  - **Options considered**:
    1. Postman's implicit scoring (every example scored on path, query, headers and body; the best score wins). Rejected: hard to
       predict and to explain, and it contradicts ADR 0020's "first enabled match in list order".
    2. Response scripts (JavaScript or Lua deciding the answer). Rejected for now: needs a script host per request on the mock
       thread; ADR 0020 already lists response scripts as out of scope.
    3. **Explicit conditions on each route, ANDed, first matching route in list order wins** (chosen): visible in the editor and in
       the file, testable, and an unconditional route placed after conditional ones is the "else".
    4. Use `RegexOptions.NonBacktracking` only. Rejected: no backreferences or lookarounds, which users copy from other tools; a
       match timeout bounds backtracking instead.
  - **Native AOT risks**: none new. `System.Text.RegularExpressions` runs in interpreter mode under Native AOT (patterns are
    user data, so no `[GeneratedRegex]`), `System.Text.Json` is used through `JsonDocument` only (no serializer, no reflection),
    the file keeps VYaml `[YamlObject]` DTOs. No package.
  - **Decision**, copy these rules exactly:
    - **Model.** A route gains an ordered list `conditions`. A condition has `source`, `name`, `operator`, `value` and `enabled`
      (default true). Disabled conditions are ignored and not validated. A route with no enabled condition matches as before.
    - **Sources** (file values): `query` (a query-string parameter), `header` (a request header), `body` (the request body), `param`
      (a path parameter captured by the route path, `:name`, `{name}` or `*`).
    - **Operators** (file values): `equals`, `notEquals`, `contains`, `notContains`, `regex`, `exists`, `missing`. `exists` and
      `missing` ignore `value` (it is not written to the file).
    - **Selection.** A route matches when its method and path match (ADR 0020) **and** every enabled condition is met. The first
      enabled matching route in list order wins. "OR" is two routes. Example: route 1 `GET /me` with `header Authorization equals
      Bearer good-token` answers 200, route 2 `GET /me` with no condition answers 403.
    - **Values of a source** (a condition is evaluated against a list of strings, possibly empty):
      - `query`: every value of the parameters whose decoded name equals `name` (ordinal, case-sensitive), decoded like
        `{{query.x}}` (`+` is a space); a key without `=` has the value `""`. Repeated keys give several values.
      - `header`: every value of the headers whose name equals `name` ignoring case (header names are case-insensitive), as
        received; a header line is one value, not split on commas. Repeated headers give several values.
      - `param`: the captured value of path parameter `name` (one value), none when the route path has no such parameter.
      - `body` with an empty `name`: the whole body decoded as UTF-8 (invalid bytes replaced), one value; none for an empty body.
        Works for any content type.
      - `body` with a JSON path `name`: the body is parsed once per request as JSON (whatever its `Content-Type`). A body that is
        empty or not valid JSON, or a path that does not resolve, gives no value. A resolved node gives one value: a string node its
        unescaped text, a number, `true`, `false` or `null` node its JSON text (`42`, `1.50`, `true`, `null`), an object or array its
        compact JSON text. Numbers compare as text, so `1.0` does not equal `1`.
    - **JSON path syntax**: an optional `$` root, then segments: `.name` (or `name` first), `['name']` or `["name"]` (any characters
      except the quote used), `[n]` (array index, 0-based, non-negative integer). Examples: `user.id`, `$.items[0].sku`,
      `['x-trace'].id`, `$` (the root value). No wildcards, filters, slices or negative indexes. Property names are case-sensitive.
      Invalid: an empty segment (`a..b`, trailing `.`), an unclosed bracket, a non-integer unquoted index.
    - **Operators over the values** (all comparisons ordinal and case-sensitive; use `(?i)` in a regex to ignore case):
      `exists` = at least one value; `missing` = no value; `equals` = some value equals `value`; `contains` = some value contains
      `value`; `regex` = some value matches `value`; `notEquals` = not `equals`; `notContains` = not `contains`. So `notEquals` and
      `notContains` are met when the value is absent (a missing header is "not equal" to anything).
    - **Regex**: .NET syntax, `RegexOptions.CultureInvariant`, unanchored search (write `^...$` to anchor), match timeout 100 ms per
      value. A timeout counts as "no match" for that value (the route does not match through it). A pattern that does not compile
      is a validation error at save time with the parser's message, so it never reaches a running server.
    - **Validation** (Save and Start refuse, as for other route errors): unknown source or operator; blank `name` for `query`,
      `header` or `param`; a `header` name that is not an HTTP token; a `body` name that is not a valid JSON path (an empty name is
      valid); a `regex` value that does not compile.
    - **Selection headers (Postman compatible)**: when the request carries `x-mock-response-name`, the first enabled route matching
      method and path whose name equals the header value (trimmed, ignoring case) wins **without evaluating its conditions**; else,
      when it carries `x-mock-response-code` (an integer), the first such route whose status equals it wins, also without
      conditions. `x-mock-response-name` is tried first. When the header selects nothing, normal selection applies. The headers stay
      in the request and in the log.
    - **No match**: unchanged (`404`, ADR 0020) when no route matches method and path. When at least one enabled route matched
      method and path but its conditions were not met, the 404 body is
      `{"error":"No mock route matches GET /path","unmetConditions":["Route A","Route B"]}` (route names in list order) so the
      user sees why. The log records "no match" as before; a matched route is logged by name as before.
    - **File**: the `conditions` key is written only when the list is not empty, so files without conditions are unchanged;
      `version` stays 1. A Yaapic build older than this feature ignores the key and the routes match without conditions.
    - **Out of scope**: OR groups and nested logic, numeric or date comparisons (`greaterThan`...), conditions on cookies or the
      method, form-body fields (`application/x-www-form-urlencoded` is matched as text with `body` and an empty name), JSON Schema
      matching, Postman's `x-mock-match-request-body` / `x-mock-match-request-headers` switches (explicit conditions replace them),
      templating from a JSON path (`{{body.user.id}}`), variables in condition values.
- `docs/adr/README.md`: add `| [0028](0028-mock-route-conditions.md) | Conditional matching for mock routes | Accepted |` after 0027.
- ADR 0020: at the end of "Matching" add "Routes can also carry conditions on the query string, headers, body and path parameters
  (ADR 0028)."; in "Out of scope" replace "matching on query, headers or body, " with nothing and append "(conditional matching is
  ADR 0028)" after "WebSocket mocks". Change nothing else in ADR 0020.

## Out of scope

Code (M6-85 to M6-92), user docs (M6-93).

## Acceptance criteria

- [ ] `docs/adr/0028-mock-route-conditions.md` exists with the sections and every rule above; the ADR index lists it.
- [ ] ADR 0020 carries the two edits above and nothing else (`rtk git diff` shows only those lines).
- [ ] Markdown links resolve (open each relative link target). No code changed.

## Suggested commit message

`docs(adr): add ADR 0028 for mock route conditions`
