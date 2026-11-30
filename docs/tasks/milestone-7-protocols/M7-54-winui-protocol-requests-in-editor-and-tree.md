# M7-54: WinUI: protocol picker, new-request menus, badges and editor layout

Status: todo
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

- [ ] AOT publish of `Yaapic.App.WinUI`: 0 IL2xxx/IL3xxx warnings; the exe starts.
- [ ] Runtime check: create each kind from the folder menu and from the tab drop-down; the badges show in the tree and tabs; switching the
  protocol of a new tab changes the tabs and the response area; an HTTP request behaves as before. Record anything not run in Notes.
- [ ] 0 warnings, all tests green.

## Suggested commit message

`feat(winui): show protocol requests in the editor, tree and tabs`
