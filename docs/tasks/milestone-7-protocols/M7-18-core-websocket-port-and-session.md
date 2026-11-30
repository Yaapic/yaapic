# M7-18: Core: WebSocket port and session

Status: todo
Platform: any
Depends on: M7-08, M7-09

## Goal

The WebSocket connector port and the session that connects, sends composer messages, logs what arrives and closes (ADR 0026,
"Common", "WebSocket").

## Design decisions

- Read first: ADRs 0024 and 0026; M7-08 (`ProtocolTarget`), M7-09 (`MessageLog`, `PayloadCodec`, `SessionState`,
  `RealtimeConnectException`).
- `src/Yaapic.Core/Realtime/WebSockets/`:
  - `WebSocketConnectRequest(Uri Url, IReadOnlyList<KeyValueEntry> Headers, IReadOnlyList<string> Subprotocols, TimeSpan ConnectTimeout)`.
  - `RealtimeFrame(bool IsBinary, byte[] Data)` (text frames carry UTF-8 bytes).
  - `WebSocketReceive(RealtimeFrame? Frame, int? CloseCode, string? CloseReason, bool TooBig)`: a frame, or the end of the connection.
  - `IWebSocketConnector`: `Task<IWebSocketConnection> ConnectAsync(WebSocketConnectRequest request, CancellationToken ct)` (throws
    `RealtimeConnectException`).
  - `IWebSocketConnection : IAsyncDisposable`: `string? Subprotocol`, `IReadOnlyList<string> SkippedHeaders`,
    `Task SendAsync(RealtimeFrame frame, CancellationToken ct)`, `Task<WebSocketReceive> ReceiveAsync(CancellationToken ct)` (throws on a
    broken connection), `Task CloseAsync(int code, string reason, CancellationToken ct)`.
  - `WebSocketSession : IAsyncDisposable`, constructor `(IWebSocketConnector connector, MessageLog log, TimeProvider time)`:
    `SessionState State`, event `StateChanged`;
    `Task ConnectAsync(ProtocolTarget target, string subprotocols, CancellationToken ct)`: only from `Disconnected`; splits the
    subprotocols on `,` (trimmed, empties dropped); logs unresolved names ("Unresolved variables: a, b"), each skipped header
    ("Header {0} was not sent: the WebSocket handshake sets it."), then "Connected to {0} in {1} ms" (plus " (subprotocol {2})"), or
    "Could not connect: {0}" (with " (HTTP {status})") and back to `Disconnected`; starts a receive loop.
    Receive loop: text frames decoded with `PayloadCodec.TryDecodeUtf8` (fallback binary), logged `Received` with label `""`; `TooBig` ->
    close 1009 "Message too big" and log it; a close -> "Closed by the server: {code} {reason}"; an exception -> "Connection lost: {0}";
    then `Disconnected`.
    `Task<string?> SendAsync(string resolvedText, MessageFormat format, CancellationToken ct)`: only when `Connected`;
    `PayloadCodec.Encode` errors are returned (nothing sent, nothing logged); sent messages are logged `Sent`.
    `Task DisconnectAsync()`: `Disconnecting`, close 1000 "Normal closure" (5 s cap, then abort through `DisposeAsync`), "Disconnected".
    `DisposeAsync` disconnects silently.
  - System line texts go through `Strings` (EN and FR), one string per line above.

## Out of scope

The `ClientWebSocket` adapter (M7-19), the view model (M7-47).

## Acceptance criteria

- [ ] Tests in `Yaapic.Core.Tests/Realtime/` with a `FakeWebSocketConnector` (in `Yaapic.TestDoubles`, scripted frames and closes): connect
  success and failure lines and states; subprotocol parsing and display; skipped headers logged; text, binary and invalid-UTF-8 frames;
  send in each format and an invalid JSON send returning the error; send while disconnected refused; server close; too-big; exception in
  receive; user disconnect sends 1000; dispose while connected; `StateChanged` order.
- [ ] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(core): add the WebSocket session`
