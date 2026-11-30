# M7-54: WinUI: protocol picker, new-request menus, badges and editor layout

Status: done
Platform: windows
Depends on: M7-52

## Goal

The WinUI request editor switches its layout by protocol, and protocol requests can be created and recognized in the tree and the tabs
(ADR 0024, "Editor", "Creation", "Badges").

## Design decisions

- Read first: ADR 0024 (tab table), M7-42 (flags), M7-43 (choices, strings); `Views/RequestEditorView.xaml(.cs)` (URL bar, method picker,
  request tabs, response panel host), `MainWindow.xaml` (tree item template with the method badge, folder context menu, tab strip "+"),
  the existing method badge colours in `BrushMap`.
- URL bar: a protocol `ComboBox` (`Protocols`, `ProtocolPickerEnabled`) before the method picker; the method picker visible when `IsHttp`;
  the primary button shows `Session.PrimaryText` and runs `Session.PrimaryCommand` when not HTTP (Send otherwise); next to it the
  `Session.StateText` for session protocols.
- Request tabs shown by the `Shows*` flags; protocol-specific tabs are placeholders here (an empty `ContentControl` per protocol named
  `WebSocketPane`, `SocketIoPane`, `MqttPane`, `GrpcPane`, filled by M7-55 to M7-57). `ProtocolUnavailable` shows its text.
- Response area: the response panel for HTTP; `MessageLogView` (M7-53) bound to `Session.Log` for WebSocket, SSE, Socket.IO and MQTT;
  gRPC is left to M7-57.
- Tree: the badge shows `MethodText` (now `WS`, `SSE`, `SIO`, `MQTT`, `gRPC`) with a neutral protocol brush (new `BrushMap.ProtocolBadge`).
  Folder context menu: a "New..." submenu (`request.newMenu`) with the eight choices (`NewRequestOfKindCommand`). Tab strip: a drop-down
  arrow next to "+" with the same list (`TabsViewModel.NewTab(choice)`). Tab headers show the badge.

## Out of scope

The protocol panes (M7-55 to M7-57), GraphQL and SOAP (M7-58, M7-59).

## Acceptance criteria

- [x] AOT publish of `Yaapic.App.WinUI`: 0 IL2xxx/IL3xxx warnings; the exe starts.
- [x] Runtime check: create each kind from the folder menu and from the tab drop-down; the badges show in the tree and tabs; switching the
  protocol of a new tab changes the tabs and the response area; an HTTP request behaves as before. Record anything not run in Notes.
- [x] 0 warnings, all tests green.

## Notes

AOT publish: 0 IL2xxx/IL3xxx warnings; the exe starts and a new tab (Ctrl+T) shows the protocol picker beside the method picker. Not run by hand: creating each kind from the folder menu and the tab drop-down, switching protocols in a tab (no protocol session exists in the factory yet, so non-HTTP tabs show the unavailable text).

## Suggested commit message

`feat(winui): show protocol requests in the editor, tree and tabs`
