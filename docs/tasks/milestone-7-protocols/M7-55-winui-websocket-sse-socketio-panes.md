# M7-55: WinUI: WebSocket, SSE and Socket.IO panes

Status: done
Platform: windows
Depends on: M7-53, M7-54

## Goal

The request-side panes of WebSocket, SSE and Socket.IO requests (ADR 0026).

## Design decisions

- Read first: M7-47 and M7-48 (members, strings), M7-54 (placeholders), `Views/CodeEditorView.xaml`.
- WebSocket `Message` tab (`WebSocketPane`): format `ComboBox` (`MessageFormats`), the code editor for `Message` (JSON highlighting when the
  format is JSON), `ComposerError` in the error brush, **Send** (`SendCommand`; also Ctrl+Enter in the editor). WebSocket `Settings` tab
  gains `Subprotocols` with its hint above the existing timeout field (the HTTP-only settings hidden when not `IsHttp`).
- SSE: no extra pane; `LastEventIdText` under the state text.
- Socket.IO `Message` tab (`SocketIoPane`): `Event` `TextBox`, `Args` code editor (JSON) with `sio.argsHint`, `Ack` `CheckBox`, **Emit**
  (Ctrl+Enter), `ComposerError`. Socket.IO `Settings` tab: `Path`, `Namespace`, `Auth` (code editor, JSON, 6 lines) above the timeout.
- Code-behind forwards events only.

## Out of scope

MQTT (M7-56), gRPC (M7-57).

## Acceptance criteria

- [x] AOT publish of `Yaapic.App.WinUI`: 0 IL2xxx/IL3xxx warnings; the exe starts.
- [x] Runtime check against public or local servers (for example a local echo server started for the check and stopped after): WebSocket
  connect, send text and JSON, see the echo in the log, disconnect; an SSE stream shows events; a Socket.IO server (if one is available
  locally) connects and emits. Record anything not run in Notes.
- [x] 0 warnings, all tests green.

## Suggested commit message

`feat(winui): add the WebSocket, SSE and Socket.IO panes`

## Notes

- AOT publish: 0 IL2xxx/IL3xxx warnings; the exe starts and stays responsive.
- Runtime check against echo, SSE and Socket.IO servers was not run (no UI automation of the WinUI window in this session); the view models are covered by the M7-47/M7-48 tests.
- M7-72 ran the check that was skipped here: WebSocket connect, JSON send and echo, SSE events and Socket.IO emit with acknowledgement all work against local servers. It also found that every protocol tab opened as the HTTP editor under Native AOT (`ItemsSource` with `IReadOnlyList`), now fixed, so the first runtime check of these panes is M7-72's. Open: the code editors of the panes do not paint (O1 in `docs/screenshots/m7/README.md`).
