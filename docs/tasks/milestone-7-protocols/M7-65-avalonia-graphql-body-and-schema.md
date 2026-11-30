# M7-65: Avalonia: GraphQL body and schema explorer

Status: todo
Platform: unix
Depends on: M7-52, M7-58

## Goal

The Avalonia GraphQL body pane and schema explorer, matching M7-58.

## Design decisions

- Read first: M7-58 (layout and behaviour, and its Notes on GraphQL highlighting), M7-44, M7-45;
  `src/Yaapic.App.Avalonia/Views/RequestEditorView.axaml` (body pane by kind).
- Same content as M7-58: query editor, variables editor with Format and error, operation name, the collapsible schema explorer (Fetch schema,
  progress, error, summary, search, roots, types, fields with type links, input fields, enum values, Back). Compiled bindings; code-behind
  forwards events only.

## Out of scope

SOAP (M7-66).

## Acceptance criteria

- [ ] AOT publish of `Yaapic.App.Avalonia` for the host RID: 0 IL2xxx/IL3xxx warnings; the exe starts and exits cleanly.
- [ ] Runtime check on macOS or Linux as in M7-58; if not possible, say so in Notes and tick only the build and AOT items.
- [ ] 0 warnings, all tests green.

## Suggested commit message

`feat(avalonia): add the GraphQL body and schema explorer`
