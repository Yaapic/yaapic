# M7-45: ViewModel: GraphQL schema explorer

Status: done
Platform: any
Depends on: M7-13, M7-44

## Goal

Fetch the schema of a GraphQL endpoint and browse it next to the query (ADR 0025, "Schema explorer").

## Design decisions

- Read first: ADR 0025; M7-13 (`GraphQlIntrospection`, `GraphQlSchemaReader`); `RequestEditorViewModel` send path (which `RequestSender`
  and scopes it uses; the introspection must not go through scripts and must not raise `Sent`, so it is not recorded in the history).
- `src/Yaapic.ViewModels/GraphQl/GraphQlSchemaViewModel.cs`, created by the editor on first use (`RequestEditorViewModel.GraphQlSchema`,
  null until the body kind is GraphQL):
  - `FetchCommand` (async, cancellable): builds `ToDefinition() with { Method = Post, Body = RequestBody.GraphQl(GraphQlIntrospection.Query) }`,
    sends it through the plain `RequestSender` with the request's scopes; a failed send -> `Error` = the failure message; a non-2xx status
    -> `Error` = `Strings.GraphQlSchemaHttpError(status)` ("Could not load the schema: the server answered {0}."); otherwise
    `GraphQlSchemaReader.Read` on the UTF-8 body; its error -> `Error` = `Strings.GraphQlSchemaError(detail)` ("Could not load the schema:
    {0}").
  - `IsLoading`, `Error`, `HasSchema`, `SummaryText` (`Strings.GraphQlSchemaSummary(types)` "{0} types").
  - `Roots`: rows for the query, mutation and subscription types that exist (`GraphQlTypeRowViewModel`: `Name`, `KindText`, `Description`).
  - `Types`: every type row, filtered by `SearchText` (case-insensitive on the type name and its field names), sorted by name.
  - `SelectedType` with `Fields` (`GraphQlFieldRowViewModel`: `Name`, `ArgsText` (`(id: ID!, first: Int = 10)`, empty without arguments),
    `TypeText` (`Display()`), `Description`, `IsDeprecated`, `DeprecationReason`), `InputFields` (same row shape without arguments) and
    `EnumValues` (name, description, deprecated). Selecting a field whose named type exists selects that type (`OpenFieldTypeCommand`),
    with `BackCommand` to the previous type (a simple stack).
  - The schema lives in memory with the tab, never saved; a new fetch replaces it.
- Strings (EN and FR): the three above plus `graphQl.schema` "Schema", `graphQl.fetchSchema` "Fetch schema", `graphQl.searchTypes`
  "Search types", `graphQl.back` "Back", `graphQl.deprecated` "Deprecated".

## Out of scope

Autocompletion, inserting fields into the query, views (M7-58, M7-65).

## Acceptance criteria

- [x] Tests in `Yaapic.ViewModels.Tests/GraphQl/` with a fake transport returning the M7-13 fixture: fetch sends a POST with the introspection
  body, the request headers and auth; roots and types listed; search; field rows text; navigation to a field type and back; HTTP error,
  invalid answer and transport failure messages; `Sent` not raised; cancel.
- [x] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(viewmodels): add the GraphQL schema explorer`
