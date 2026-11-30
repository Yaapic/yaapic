# M7-67: End-to-end tests: WebSocket, SSE and Socket.IO

Status: done
Platform: any
Depends on: M7-52

## Goal

Drive WebSocket, SSE and Socket.IO requests through the real shell and adapters against loopback servers.

## Design decisions

- Read first: M6-58 (fixture style, free-port helper, time budget), `tests/Yaapic.Infrastructure.Tests/EndToEnd/LoopbackServer.cs`,
  M7-19 and M7-22 (their test servers), M7-24 (Socket.IO packets), M7-52.
- `tests/Yaapic.Infrastructure.Tests/EndToEnd/Milestone7RealtimeEndToEndTests.cs` with a test server on `HttpListener` (free loopback port)
  offering: `/ws/echo` (WebSocket echo, records the handshake headers and subprotocol), `/sse` (three events then end, honours
  `Last-Event-ID`), `/socket.io/` (a minimal scripted Engine.IO v4 / Socket.IO v5 server written in the test: open packet, namespace connect
  with auth check, ping every 200 ms, echoes `42` events back with the event name prefixed `echo:`, answers acks).
- Scenarios, all through the shell (create the request with `NewRequestOfKindCommand`, edit through the view models, save, connect with
  `PrimaryCommand`):
  - **WebSocket**: `{{baseUrl}}` from an environment, a header and a Bearer token reach the handshake; subprotocol negotiated; send text,
    JSON and Base64 and see the echoes in `Log`; a Digest request is refused with the message; disconnect; the request file on disk has the
    `protocol: websocket` section; closing the tab while connected closes the server side.
  - **SSE**: the three events with types and ids; reconnect sends `Last-Event-ID`; a 404 path shows the status and body excerpt.
  - **Socket.IO**: connect to `/admin` with an auth payload; emit with and without ack; the server's ping is answered over 1 s; a refused
    auth shows the connect error.
  - **Runner**: a folder with an HTTP request and a WebSocket request runs; the WebSocket one is `Skipped` with the M7-10 message.
  - **Export**: exporting that folder to Postman leaves the WebSocket request out with the warning.
  Keep the class under 30 s of wall time.

## Out of scope

MQTT (M7-68), gRPC (M7-69), UI tests.

## Acceptance criteria

- [x] The test class passes locally and in the CI configuration (loopback only, no external network); no port left open afterwards.
- [x] Architecture tests green, 0 warnings, all tests green.

## Suggested commit message

`test: add end-to-end tests for WebSocket, SSE and Socket.IO`
