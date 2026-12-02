# M7-58: WinUI: GraphQL body and schema explorer

Status: done
Platform: windows
Depends on: M7-52

## Goal

The GraphQL body pane with its schema explorer (ADR 0025, "Editor", "Schema explorer").

## Design decisions

- Read first: M7-44 and M7-45 (members, strings); `Views/RequestEditorView.xaml` (body pane by kind), `Views/CodeEditorView.xaml`
  (check whether LoomEditor offers a GraphQL language; use it if so, plain text otherwise, and say which in Notes).
- Body kind "GraphQL": a horizontal split: left (fills) the query code editor, below it a "Variables" header with **Format** and the
  variables code editor (JSON, 8 lines min) with `GraphQlVariablesError`, then the operation name `TextBox`; right (300 px, collapsible with a
  "Schema" toggle button) the explorer: **Fetch schema**, progress ring, `Error`, `SummaryText`, search box, the root rows, then the type list;
  selecting a type shows its fields (name, `ArgsText` muted, `TypeText` as a link that runs `OpenFieldTypeCommand`, description in a
  tooltip, deprecated ones struck through), input fields or enum values, with **Back**.

## Out of scope

SOAP (M7-59).

## Acceptance criteria

- [x] AOT publish of `Yaapic.App.WinUI`: 0 IL2xxx/IL3xxx warnings; the exe starts.
- [ ] Runtime check against a public GraphQL endpoint (for example `https://countries.trevorblades.com/`) or a local one: send a query with
  variables, fetch the schema, browse a type and back; invalid variables show the error. Record anything not run in Notes.
- [x] 0 warnings, all tests green.

## Notes

- LoomEditor 0.6.0 ships no GraphQL grammar: the query editor uses plain text (`CodeEditorView` maps unknown languages to `plaintext`); variables use JSON.
- Not run: the runtime check against a GraphQL endpoint (send with variables, fetch schema, browse a type and back, invalid variables error). Only the AOT publish, the exe start and the test suite were run.

## Suggested commit message

`feat(winui): add the GraphQL body and schema explorer`
- M7-72 fetched the schema of a local GraphQL server by introspection and showed the explorer. Not driven: sending the query with variables, invalid variables, browsing a type and back, so the box stays open. Layout findings O6 in `docs/screenshots/m7/README.md`.
