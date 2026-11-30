# M7-61: Avalonia: protocol picker, new-request menus, badges and editor layout

Status: todo
Platform: unix
Depends on: M7-54, M7-60

## Goal

The Avalonia request editor, tree and tab strip handle protocol requests as the WinUI app does after M7-54.

## Design decisions

- Read first: M7-54 (every element and its order), M7-42, M7-43; `src/Yaapic.App.Avalonia/Views/RequestEditorView.axaml(.cs)`,
  `MainWindow.axaml` (tree template, folder context menu, tab strip), `BrushMap`.
- Same structure as M7-54: protocol `ComboBox` before the method picker, primary button and state text from the session, request tabs by the
  `Shows*` flags with empty placeholders `WebSocketPane`, `SocketIoPane`, `MqttPane`, `GrpcPane`, `ProtocolUnavailable` text, the message log
  (M7-60) in the response area for session protocols, badges with `BrushMap.ProtocolBadge`, the "New..." submenu in the folder menu and a
  drop-down next to the tab "+".

## Out of scope

The protocol panes (M7-62 to M7-64), GraphQL and SOAP (M7-65, M7-66).

## Acceptance criteria

- [ ] AOT publish of `Yaapic.App.Avalonia` for the host RID: 0 IL2xxx/IL3xxx warnings; the exe starts and exits cleanly.
- [ ] Runtime check on macOS or Linux as in M7-54; if not possible, say so in Notes and tick only the build and AOT items.
- [ ] 0 warnings, all tests green.

## Suggested commit message

`feat(avalonia): show protocol requests in the editor, tree and tabs`
