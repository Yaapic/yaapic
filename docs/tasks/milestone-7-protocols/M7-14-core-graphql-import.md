# M7-14: Core: GraphQL bodies in Postman, Insomnia and Bruno imports

Status: todo
Platform: any
Depends on: M7-11

## Goal

GraphQL bodies import as GraphQL bodies instead of JSON bodies (ADR 0025, "Import and export").

## Design decisions

- Read first: ADR 0025, ADR 0017; `src/Yaapic.Core/Import/Postman/PostmanBodies.cs` (`GraphQl`), `Insomnia/InsomniaRequests.cs`
  (`application/graphql`), `Bruno/BrunoRequests.cs` (`body:graphql`, `body:graphql:vars`) and their tests.
- Postman `mode: graphql`: query = `graphql.query`; variables = `graphql.variables` when it is a string (kept as written), or compact JSON
  when it is an object; no operation name. The `Content-Type` the importer added for GraphQL is no longer added (the resolver sets it).
- Insomnia `mimeType: application/graphql`: `text` is JSON `{"query":..,"variables":..,"operationName":..}`: read the three (variables
  as compact JSON); text that does not parse imports as a GraphQL body with the whole text as query and a Warning
  `Strings.ImportGraphQlUnreadable` ("The GraphQL body could not be read; it was imported as the query text.").
- Bruno `body: graphql`: query from `body:graphql`, variables from `body:graphql:vars` (as written).
- Remove the strings `import.postmanGraphQl`, `import.brunoGraphQl` (and their uses): a GraphQL import loses nothing now.
- Strings (EN and FR): the warning above.

## Out of scope

Export (M7-15).

## Acceptance criteria

- [ ] The importer tests that expected JSON bodies for GraphQL now expect `RequestBody.GraphQl` with the right query, variables and (for
  Insomnia) operation name; string and object Postman variables; unreadable Insomnia text; no info line for GraphQL any more.
- [ ] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(import): import GraphQL bodies as GraphQL`
