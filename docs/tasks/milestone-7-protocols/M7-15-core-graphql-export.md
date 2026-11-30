# M7-15: Core: GraphQL bodies in Postman, Insomnia, Bruno and OpenAPI exports

Status: todo
Platform: any
Depends on: M7-11, M7-12

## Goal

Exports keep GraphQL bodies in each format's GraphQL form (ADR 0025, "Import and export").

## Design decisions

- Read first: ADR 0025, ADR 0017; the body mapping of `src/Yaapic.Core/Export/` for Postman (M5-38), Insomnia (M5-44), Bruno (M5-45) and
  OpenAPI (M5-43), and their tests; `GraphQlBody.Build` (M7-12).
- Postman: `body: { mode: "graphql", graphql: { query, variables } }` (variables as the text, `""` when empty; operation name dropped,
  Postman has none: report Info `Strings.ExportGraphQlOperationNameDropped` once per request that has one, "The GraphQL operation name
  was not exported.").
- Insomnia: `body: { mimeType: "application/graphql", text }` with `text` = `GraphQlBody.Build(...)` JSON (on a build error: the query,
  variables and operation name written as JSON strings with `Utf8JsonWriter`, no error).
- Bruno: `body: graphql` in the `meta`/method block, a `body:graphql { ... }` block with the query and `body:graphql:vars { ... }` with the
  variables when not empty.
- OpenAPI: request body `application/json` with `example` = the built JSON parsed (on a build error, the query text as a string example).
- The round-trip tests of M5-66 are not touched here; M7-70 covers GraphQL round trips.
- Strings (EN and FR): the one above.

## Out of scope

Import (M7-14).

## Acceptance criteria

- [ ] Exporter tests with a GraphQL request (with and without variables and operation name): exact Postman, Insomnia and Bruno fragments;
  OpenAPI example; the Info line for the dropped operation name.
- [ ] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(export): export GraphQL bodies`
