# M7-64: Avalonia: gRPC pane and response

Status: todo
Platform: unix
Depends on: M7-57, M7-61

## Goal

The Avalonia gRPC tabs and response area, matching M7-57.

## Design decisions

- Read first: M7-57 (controls and order), M7-50, M7-51, M7-61; `src/Yaapic.App.Avalonia/Views/ResponsePanelView.axaml`.
- Same content as M7-57: service and method pickers with the kind badge in the URL bar (`AutoCompleteBox` or an editable `ComboBox` for
  filtering), Message tab (editor, Example, Send and End stream when `CanSend`), Service tab (source, files, import paths, Load/Reload,
  status or error, progress), Metadata tab, the unary response (status line, Response/Headers/Trailers) or the message log for streams.
  Compiled bindings; code-behind forwards events only.

## Out of scope

GraphQL and SOAP (M7-65, M7-66).

## Acceptance criteria

- [ ] AOT publish of `Yaapic.App.Avalonia` for the host RID: 0 IL2xxx/IL3xxx warnings; the exe starts and exits cleanly.
- [ ] Runtime check on macOS or Linux as in M7-57; if not possible, say so in Notes and tick only the build and AOT items.
- [ ] 0 warnings, all tests green.

## Suggested commit message

`feat(avalonia): add the gRPC pane`
