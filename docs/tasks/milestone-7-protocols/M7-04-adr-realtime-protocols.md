# M7-04: ADR 0026: WebSocket, SSE, Socket.IO and MQTT

Status: done
Platform: any
Depends on: M7-01, M7-02

## Goal

Write ADR 0026, the reference for the four message-based protocols: transports, ports, file sections, protocol rules and limits.
Docs only. The decisions below are final (the MQTT package follows the spike M7-02).

## Design decisions (to record in the ADR)

- **Layers.** Ports and sessions in `Yaapic.Core.Realtime` (pure, tested with fakes); adapters in `Yaapic.Infrastructure.Realtime`.
  `IWebSocketConnector` -> `IWebSocketConnection`, `ISseConnector` -> `ISseStream`, `IMqttConnector` -> `IMqttConnection`.
  Socket.IO is Core code over `IWebSocketConnector`. A failed connect throws `RealtimeConnectException` (message, optional HTTP status).
- **Common.** Connect timeout: `Settings.TimeoutSeconds`, or 30 s when 0. States `Disconnected`, `Connecting`, `Connected`,
  `Disconnecting`. System lines: "Connected to {0} in {1} ms", "Disconnected", "Connection lost: {0}", "Could not connect: {0}".
  No automatic reconnection.
- **WebSocket.** `ClientWebSocket.ConnectAsync(uri, HttpMessageInvoker, ct)` over a `SocketsHttpHandler` per connection (client
  certificate added when the provider finds one), HTTP/1.1 upgrade only, `KeepAliveInterval` 30 s, `CollectHttpResponseDetails` on
  (a refused handshake reports "Server answered {status}"). URL `ws://` or `wss://`; `http://`/`https://` are converted. Request
  headers are set with `SetRequestHeader`, except `Host`, `Connection`, `Upgrade` and `Sec-WebSocket-*` (skipped with a system line).
  Options: `subprotocols` (comma-separated text; the negotiated one is shown in the connected line). Composer: one message
  (`message`) with a format (`text`, `json`, `base64`). Receive: fragments are assembled up to 16 MiB; a bigger message closes with
  1009 "Message too big". Text frames that are not valid UTF-8 are logged as binary. Disconnect sends 1000 "Normal closure"; a server
  close logs "Closed by the server: {code} {reason}".
  File: `websocket: { subprotocols: "chat, json", message: |, messageFormat: json }`.
- **SSE.** `HttpClient` GET with `Accept: text/event-stream` and `Cache-Control: no-cache`, `ResponseHeadersRead`; the connect timeout
  covers the headers only. A non-2xx status or a content type other than `text/event-stream` fails with "Server answered {status}
  {reason}" and the first 4 KiB of the body as a system line. Parsing follows the WHATWG event-stream rules (UTF-8, optional BOM,
  CR, LF or CRLF, fields `data`, `event`, `id`, `retry`, comments ignored, an event dispatched on a blank line, data lines joined
  with `\n`). Each event is a `Received` message labelled with its type (default `message`), payload the data, the id shown in the
  detail. The last id is sent as `Last-Event-ID` on the next manual connect of the same tab. An event over 1 MiB of data is truncated.
  End of stream: "Stream ended by the server". No options, no file section.
- **Socket.IO.** Socket.IO protocol v5 over Engine.IO v4, WebSocket transport only (no HTTP long-polling, no upgrade). URL `http(s)`
  or `ws(s)`; endpoint `{ws|wss}://{host}{path}?EIO=4&transport=websocket` plus the request query parameters. Options: `path`
  (default `/socket.io/`), `namespace` (default `/`), `auth` (JSON object text sent in the CONNECT packet, optional), composer
  `event`, `args` (JSON text: an array is the argument list, any other value is one argument, blank is none), `ack` (bool).
  Flow: read the Engine.IO open packet `0{...}` (`sid`, `pingInterval`, `pingTimeout`, `maxPayload`), send `40` (with `{ns},` when the
  namespace is not `/`, then the auth JSON), wait for `40...` (connected) or `44...` (connect error, its `message` shown). Engine.IO
  ping `2` is answered `3`; no ping within `pingInterval + pingTimeout` ends with "Connection lost: ping timeout". Events `42` are
  logged with the event name as label and the arguments as a JSON array; an emit with `ack` gets an id (1, 2, ...) and its `43`
  answer is logged as "ack {id}"; a server event asking for an ack is answered `43{id}[]` automatically. Binary packets (`45`, `46`)
  are logged as "Binary Socket.IO packets are not supported" and ignored. Disconnect sends `41` then closes the WebSocket with 1000;
  a server `41` logs "Disconnected by the server".
  File: `socketio: { path: /socket.io/, namespace: /, auth: |, event: chat, args: |, ack: false }` (defaults omitted).
- **MQTT.** Package from the spike (plan: `MQTTnet` 5.x). Versions 3.1.1 (default) and 5.0. URL `mqtt://host[:1883]` or
  `mqtts://host[:8883]` (`tcp://` and `ssl://` accepted as aliases; path ignored). Options: `clientId` (blank: `yaapic-` plus 8 random
  hex characters per connect), `username`, `password` (variables allowed, so `{{secret}}` works), `version` (`3.1.1`, `5.0`),
  `keepAliveSeconds` (0 to 65 535, default 60), `cleanSession` (default true), `subscriptions` (each `topic`, `qos` 0 to 2,
  `enabled`), composer `topic`, `payload`, `payloadFormat`, `qos`, `retain`. After connect every enabled subscription is subscribed;
  toggling one while connected subscribes or unsubscribes at once. Received messages are labelled with the topic, the detail shows
  QoS and retain. Will messages and MQTT 5 properties are out of scope.
  File: `mqtt: { clientId: "", username: "", password: "", version: "3.1.1", keepAliveSeconds: 60, cleanSession: true,
  subscriptions: [ { topic: "sensors/#", qos: 0, enabled: true } ], topic: "", payload: |, payloadFormat: text, qos: 0, retain: false }`
  (defaults omitted).
- **Limits.** Log 5 000 messages per tab, 1 MiB payload kept per message (ADR 0024).

## Out of scope

Code, UI.

## Acceptance criteria

- [x] `docs/adr/0026-realtime-protocols.md` contains every decision above (status Accepted; options considered: `ClientWebSocket`
  versus a third-party WebSocket library, an existing Socket.IO client package versus an in-house codec (reflection-based JSON
  rejected for AOT), MQTTnet versus an in-house codec with the spike result; Native AOT notes); `docs/adr/README.md` lists it.
- [x] No code changed; the build still has 0 warnings.

## Suggested commit message

`docs(adr): add ADR 0026 realtime protocols`
