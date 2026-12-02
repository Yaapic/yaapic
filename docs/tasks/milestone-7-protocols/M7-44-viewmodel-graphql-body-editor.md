# M7-44: ViewModel: GraphQL body editor

Status: done
Platform: any
Depends on: M7-12

## Goal

The request editor edits GraphQL bodies: query, variables with live validation, operation name (ADR 0025, "Editor").

## Design decisions

- Read first: ADR 0025; `src/Yaapic.ViewModels/Requests/RequestEditorViewModel.cs` (body kinds, raw text, `ToDefinition`, load,
  `IsDirty`), M7-12 (`GraphQlBody.Build`).
- `RequestEditorViewModel`:
  - `BodyKinds` includes `BodyKind.GraphQl` (after `Raw`; display text "GraphQL").
  - Observable `GraphQlQuery`, `GraphQlVariables`, `GraphQlOperationName`; `GraphQlVariablesError` (null when blank or a JSON object or
    `null`; otherwise `Strings.GraphQlVariablesInvalid(detail)`, recomputed on change); `IsGraphQlBody`.
  - `PrettifyGraphQlVariablesCommand` (indented JSON when it parses, else no change).
  - Load and `ToDefinition` map `RequestBody.GraphQl`; switching to the GraphQL kind keeps the three texts typed before (like the other kinds
    keep theirs); dirty tracking covers them.
  - Send is not disabled by invalid variables: the send then fails with the M7-12 message, shown in the response panel.
- Strings (EN and FR): `body.graphQl` "GraphQL", `graphQl.query` "Query", `graphQl.variables` "Variables", `graphQl.operationName`
  "Operation name", `graphQl.prettify` "Format".

## Out of scope

The schema explorer (M7-45), views (M7-58, M7-65).

## Acceptance criteria

- [x] Tests in `Yaapic.ViewModels.Tests/Requests/`: load a GraphQL request, edit, save round trip; variables validation for blank, object,
  `null`, array and invalid JSON; prettify; kind switch keeps texts; dirty flag; sending with invalid variables shows the failure (fake
  transport not called).
- [x] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(viewmodels): edit GraphQL bodies`
