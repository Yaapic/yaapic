# M6-86: YAML: route conditions in the mock server file

Status: done
Platform: any
Depends on: M6-85

## Goal

Read and write the `conditions` list of a route in `mocks/<slug>.mock.yaml` (ADR 0028, "File") and document it.

## Design decisions

- Read first: ADR 0028, M6-28, M6-85, `src/Yaapic.Infrastructure/Storage/MockServerFileDto.cs`, `MockServerYamlSerializer.cs`,
  `FileMockServerStore.cs`, the "Mock server file" section of `docs/file-format.md`.
- `MockServerFileDto.cs`: add `public List<MockConditionFileDto>? Conditions { get; set; }` to `MockRouteFileDto` (after `DelayMs`) and
  `[YamlObject(NamingConvention.LowerCamelCase)] internal partial class MockConditionFileDto` with `string? Source`, `string? Name`,
  `string? Operator`, `string? Value`, `bool? Enabled`.
- `MockServerYamlSerializer`:
  - Write: `conditions` only when the route has at least one condition (null otherwise, so files without conditions are byte-for-byte
    unchanged; check how null members are omitted today and do the same). Per condition, in this key order: `source`, `name`,
    `operator`, `value` (omitted when `MockConditionOperators.UsesValue(operator)` is false), `enabled`. Values are plain YAML
    scalars, quoted by VYaml as needed (a value like `Bearer abc`, `^\d+$` or `'x'` must round-trip exactly).
  - Read: a missing `conditions` gives `[]`; per condition a missing `source`, `name`, `operator` or `value` gives `""`, a missing
    `enabled` gives `true`. Unknown source or operator values are kept as written (the validator reports them, M6-85).
  - `version` stays 1.
- Confirm with a test that a file carrying an unknown route key still loads (VYaml skips unknown keys); if it does not, record it in
  Notes (older builds would then fail to read files with conditions, which ADR 0028 must mention).
- `docs/file-format.md`, "Mock server file": after the route keys sentence add "`conditions` (optional, omitted when empty): a list of
  `source` (`query`, `header`, `body` or `param`), `name` (parameter or header name, a JSON path such as `user.id` or `$.items[0].sku` for
  `body`, empty for the whole body), `operator` (`equals`, `notEquals`, `contains`, `notContains`, `regex`, `exists`, `missing`), `value`
  (omitted for `exists` and `missing`) and `enabled` (default true). All enabled conditions must match; rules in
  [ADR 0028](adr/0028-mock-route-conditions.md)." and extend the example with a second route:

  ```yaml
  - id: 33333333-3333-3333-3333-333333333333
    name: Current user
    enabled: true
    method: GET
    path: /me
    status: 200
    headers:
    - key: Content-Type
      value: application/json
      enabled: true
    body: |
      {"id": 1}
    delayMs: 0
    conditions:
    - source: header
      name: Authorization
      operator: equals
      value: Bearer test-token
      enabled: true
  ```

## Out of scope

Evaluation (M6-87), UI.

## Acceptance criteria

- [x] Tests in `Yaapic.Infrastructure.Tests` (next to the existing mock store tests): round trip of conditions of every source and
  operator, a disabled condition, values with spaces, quotes, backslashes and a leading `^`; `value` absent from the YAML text for
  `exists`/`missing`; a route without conditions writes no `conditions` key (the existing expected-literal test is unchanged); the YAML
  text of a route with one condition matches an expected literal; missing keys read as the defaults above; an unknown operator
  round-trips.
- [x] `docs/file-format.md` updated as above; Markdown links resolve.
- [x] Architecture tests green, 0 warnings, XML docs, all tests green; no IL2xxx/IL3xxx in the build.

## Suggested commit message

`feat(infrastructure): store mock route conditions`
