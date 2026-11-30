# M7-19: Infrastructure: ClientWebSocket connector

Status: todo
Platform: any
Depends on: M7-18

## Goal

`IWebSocketConnector` over the framework's `ClientWebSocket` (ADR 0026, "WebSocket").

## Design decisions

- Read first: ADR 0026; M7-18 (port); `src/Yaapic.Infrastructure/Http/HttpClientTransport.cs` and `DefaultHttpClient.cs` (handler settings,
  how a client certificate from `IClientCertificateProvider.FindAsync` is used and how a lookup error is reported).
- `src/Yaapic.Infrastructure/Realtime/ClientWebSocketConnector.cs`, constructor `(IClientCertificateProvider certificates)`:
  - One `SocketsHttpHandler` per connection (`ConnectTimeout` = the request timeout, the client certificate added to
    `SslOptions.ClientCertificates` when found; a lookup error throws `RealtimeConnectException` with its message), wrapped in an
    `HttpMessageInvoker` owned by the connection.
  - `ClientWebSocket` options: `KeepAliveInterval` 30 s, `CollectHttpResponseDetails = true`, each subprotocol added, each header set
    with `SetRequestHeader` except `Host`, `Connection`, `Upgrade` and names starting `Sec-WebSocket-` (case-insensitive), which go to
    `SkippedHeaders`.
  - `ConnectAsync` with a linked token cancelled after `ConnectTimeout`; `WebSocketException` -> `RealtimeConnectException(message,
    (int?)HttpStatusCode when not 0)`; the timeout -> "Timed out after {0} s".
  - `ReceiveAsync`: reads into a pooled buffer until `EndOfMessage`, assembling up to 16 MiB (`TooBig` when exceeded, without reading
    the rest); a close message -> `CloseCode`/`CloseReason` (`CloseStatus`, `CloseStatusDescription`).
  - `SendAsync`: one `SendAsync` with `EndOfMessage = true`, text or binary type; sends are serialized with a `SemaphoreSlim`.
  - `CloseAsync`: `CloseAsync(code, reason)` when the state allows, else `Abort`. `DisposeAsync` aborts and disposes the socket and the
    invoker.

## Out of scope

The session (M7-18), composition (M7-52).

## Acceptance criteria

- [ ] Tests in `Yaapic.Infrastructure.Tests/Realtime/` against a loopback `HttpListener` WebSocket echo server on a free port: connect,
  text and binary echo, a 70 KiB message assembled from fragments, a message over the cap reports `TooBig` (cap made injectable through an
  internal constructor for the test), subprotocol negotiation, a custom header received by the server, a reserved header skipped, a
  refused handshake (the server answers 403) gives status 403, server close code and reason, connect timeout to a listener that never
  answers.
- [ ] Architecture tests green, 0 warnings, XML docs, all tests green; no port left open.

## Suggested commit message

`feat(infrastructure): connect WebSockets with ClientWebSocket`
