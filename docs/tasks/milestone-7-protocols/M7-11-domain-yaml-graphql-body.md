# M7-11: Domain and YAML: GraphQL body

Status: done
Platform: any
Depends on: M7-03

## Goal

A request body can be a GraphQL query with variables and an operation name, saved in the request file (ADR 0025, "Body kind", "File").

## Design decisions

- Read first: ADR 0025; `src/Yaapic.Domain/Http/BodyKind.cs`, `RequestBody.cs`; `src/Yaapic.Infrastructure/Storage/RequestFileDto.cs`
  (`BodyDto`), `RequestYamlSerializer.cs` (body mapping).
- `BodyKind.GraphQl` appended (after `Binary`).
- `RequestBody`: init-only `string GraphQlVariables { get; init; } = ""` and `string GraphQlOperationName { get; init; } = ""`, both part
  of `Equals`/`GetHashCode`; `static RequestBody GraphQl(string query, string variables = "", string operationName = "")` (kind
  `GraphQl`, content type `Json`, `Text` = query).
- YAML: `body.type` `graphql`; `BodyDto` gains `variables` (literal block when multi-line) and `operationName`, written only for GraphQL
  bodies and only when not empty. Reading `type: graphql` builds `RequestBody.GraphQl`.
- Every `switch` over `BodyKind` that has no default branch gets a `GraphQl` case: grep `BodyKind.` across `src/`; the editor, resolver,
  importers and exporters get their real behaviour in M7-12, M7-14, M7-15 and M7-44; until then the resolver treats `GraphQl` like
  `Raw` (sends the query text) so nothing breaks.
- `docs/file-format.md`: the GraphQL body example.

## Out of scope

Sending (M7-12), the editor (M7-44).

## Acceptance criteria

- [x] Tests: domain equality including the two new members; YAML round trip of a GraphQL body with and without variables and operation
  name (exact YAML text for one case); existing request fixtures unchanged.
- [x] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(domain): add the GraphQL body kind`
