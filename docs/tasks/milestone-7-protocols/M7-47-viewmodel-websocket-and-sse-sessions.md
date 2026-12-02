# M7-47: ViewModel: WebSocket and SSE sessions

Status: done
Platform: any
Depends on: M7-21, M7-42

## Goal

The session view models of WebSocket and SSE requests: options, connect, disconnect, the WebSocket composer (ADR 0026, "WebSocket",
"SSE").

## Design decisions

- Read first: ADR 0026; M7-42 (`ProtocolSessionViewModel`, `ProtocolSessionFactory`, `RequestEditorViewModel.ResolveTargetAsync` and
  `CurrentVariables`), M7-18 (`WebSocketSession`), M7-21 (`SseSession`), M7-41.
- `src/Yaapic.ViewModels/Protocols/`:
  - Shared behaviour in `ProtocolSessionViewModel` helpers (add them there if missing): `StateText` from `SessionState`
    (`Strings.SessionDisconnected` "Disconnected", `SessionConnecting` "Connecting...", `SessionConnected` "Connected",
    `SessionDisconnecting` "Disconnecting..."), `IsActive` = not `Disconnected`, state changes posted to the UI context, `PrimaryText`
    "Connect"/"Disconnect" (`Strings.SessionConnect`, `SessionDisconnect`), `PrimaryCommand` toggles; a failed `ResolveTargetAsync` logs
    "Could not connect: {0}" through `MessageLog.AddSystem` and stays disconnected.
  - `WebSocketSessionViewModel(RequestEditorViewModel editor, IWebSocketConnector connector, TimeProvider time, IDialogService dialogs)`:
    `Subprotocols`, `Message`, `MessageFormat` (+ `static MessageFormats`), `ComposerError`, `SendCommand` (enabled when connected and the
    message is not empty): resolves `{{variables}}` in the message with `editor.CurrentVariables()`, logs unresolved names, calls
    `SendAsync`; an error goes to `ComposerError` (cleared on the next edit). `ApplyTo`/`Load` map `WebSocketOptions`; edits raise `Changed`.
    Variables in `Subprotocols` are resolved at connect.
  - `SseSessionViewModel(RequestEditorViewModel editor, ISseConnector connector, TimeProvider time, IDialogService dialogs)`: no options
    (`ApplyTo` returns the definition, `Load` does nothing); `LastEventIdText` (`Strings.SseLastEventId(id)` "Last event id: {0}", empty
    when none).
  - `ProtocolSessionFactory` gets the `WebSocket` and `Sse` cases.
- Strings (EN and FR): the ones above plus `ws.message` "Message", `ws.format` "Format", `ws.formatText` "Text", `ws.formatJson` "JSON",
  `ws.formatBase64` "Base64", `ws.send` "Send", `ws.subprotocols` "Subprotocols", `ws.subprotocolsHint` "Comma-separated, for example
  graphql-transport-ws, json".

## Out of scope

Socket.IO (M7-48), MQTT (M7-49), views.

## Acceptance criteria

- [x] Tests in `Yaapic.ViewModels.Tests/Protocols/` with `FakeWebSocketConnector` and `FakeSseConnector`: connect and disconnect states and
  texts; a resolve failure (Digest) logged; subprotocols passed; send with a resolved variable and an unresolved one; JSON and Base64 errors
  in `ComposerError`; send disabled while disconnected; options round trip through the editor's save; received messages appear in `Log`;
  SSE last event id text; the protocol picker is disabled while connected.
- [x] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(viewmodels): add the WebSocket and SSE sessions`
