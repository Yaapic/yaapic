# M7-48: ViewModel: Socket.IO session

Status: todo
Platform: any
Depends on: M7-24, M7-47

## Goal

The Socket.IO session view model: options, connect, emit (ADR 0026, "Socket.IO").

## Design decisions

- Read first: ADR 0026; M7-24 (`SocketIoSession`), M7-47 (the shared session behaviour and the WebSocket view model to follow).
- `src/Yaapic.ViewModels/Protocols/SocketIoSessionViewModel.cs(RequestEditorViewModel editor, IWebSocketConnector connector, TimeProvider
  time, IDialogService dialogs)`:
  - Options `Path`, `Namespace`, `Auth` (multi-line JSON), composer `Event`, `Args` (multi-line JSON), `Ack`; `ComposerError`.
  - Connect: resolves `{{variables}}` in path, namespace and auth (`editor.CurrentVariables()`), then `SocketIoSession.ConnectAsync`.
  - `EmitCommand` (enabled when connected and `Event` is not blank): resolves variables in the event name and args, calls `EmitAsync`;
    errors to `ComposerError`.
  - `ApplyTo`/`Load` map `SocketIoOptions`; edits raise `Changed`.
  - `ProtocolSessionFactory` gets the `SocketIo` case.
- Strings (EN and FR): `sio.path` "Path", `sio.namespace` "Namespace", `sio.auth` "Auth payload (JSON)", `sio.event` "Event",
  `sio.args` "Arguments (JSON)", `sio.argsHint` "An array is sent as several arguments.", `sio.ack` "Expect acknowledgement",
  `sio.emit` "Emit".

## Out of scope

Views (M7-55, M7-62).

## Acceptance criteria

- [ ] Tests with `FakeWebSocketConnector` scripting a Socket.IO server: connect with a custom namespace and auth (packets sent); emit with
  and without ack; invalid args error; emit disabled when the event is blank; variables resolved in event and args; options round trip;
  received events in `Log`.
- [ ] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(viewmodels): add the Socket.IO session`
