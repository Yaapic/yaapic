# M7-24: Core: Socket.IO session

Status: todo
Platform: any
Depends on: M7-18, M7-23

## Goal

A Socket.IO client session over the WebSocket port: handshake, namespace connect, heartbeat, events, acknowledgements and disconnect
(ADR 0026, "Socket.IO").

## Design decisions

- Read first: ADR 0026; M7-18 (`IWebSocketConnector`, `WebSocketSession` for the state and line conventions), M7-23 (codec, URL).
- `src/Yaapic.Core/Realtime/SocketIo/SocketIoSession.cs` (`IAsyncDisposable`), constructor `(IWebSocketConnector connector, MessageLog log,
  TimeProvider time)`; `State`, `StateChanged`.
- `Task ConnectAsync(ProtocolTarget target, SocketIoOptions options, CancellationToken ct)` (options already variable-resolved):
  1. `SocketIoUrl.Build(target.Url, options.Path, [])` (the target URL already carries the request params); connect through the port with
     the target headers and no subprotocol.
  2. Wait (within the connect timeout) for the Engine.IO `Open` packet; read ping interval and timeout.
  3. Send the Socket.IO `Connect` packet for the namespace with `options.Auth` as data when not blank (must be a JSON object: else
     "Could not connect: the auth payload must be a JSON object." without sending).
  4. Wait for `Connect` on that namespace -> `Connected`, "Connected to {0} in {1} ms (sid {2})"; `ConnectError` -> "Could not connect:
     {message}" (the `message` member of its data), close the WebSocket, `Disconnected`.
- Receive loop: Engine.IO `Ping` -> send `Pong`; `Close` -> "Disconnected by the server"; `Message` -> Socket.IO packet of our namespace:
  `Event` -> log `Received`, label = event name, text = args JSON array; when it has an id, send `Ack` with `[]` and log the system line
  "Acknowledged {0} #{1}"; `Ack` -> log `Received`, label "ack {id}", text = data; `Disconnect` -> "Disconnected by the server", close;
  binary types -> system line "Binary Socket.IO packets are not supported." (ignored); packets of other namespaces ignored. A heartbeat
  timer (`TimeProvider`): no packet at all for `pingInterval + pingTimeout` -> "Connection lost: ping timeout", close.
- `Task<string?> EmitAsync(string eventName, string argsText, bool ack, CancellationToken ct)`: event name required ("Enter an event
  name."); `BuildEventData` errors returned; with `ack` the next id (1, 2, ...) is added; logged `Sent` with label = event name (plus
  " #id" when acked), text = the args array.
- `Task DisconnectAsync()`: send `Disconnect` for the namespace, close the WebSocket with 1000, "Disconnected". `DisposeAsync` likewise,
  silently.
- Strings (EN and FR) for every new line.

## Out of scope

The view model (M7-48), HTTP long-polling.

## Acceptance criteria

- [ ] Tests with `FakeWebSocketConnector` scripting the server packets: default and custom namespace handshake (exact packets sent); auth
  payload sent and an invalid one refused; connect error message; ping answered; heartbeat timeout with a manual `TimeProvider`; events
  with and without server ack id; emit with and without ack and the ack answer logged; binary packet ignored; other namespace ignored;
  server disconnect; user disconnect sends `41`/`41/admin,` then close 1000.
- [ ] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(core): add the Socket.IO session`
