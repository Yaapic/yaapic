# ADR 0026: WebSocket, SSE, Socket.IO and MQTT

Status: Accepted

See also: [ADR 0024](0024-protocol-requests.md) (protocol requests), [the M7 spike](../spikes/m7-protocols.md) (MQTTnet under Native
AOT). Milestone 7 cards implement this ADR; it is their reference.

## Context

WebSocket, Server-Sent Events (SSE), Socket.IO and MQTT are message-based: a connection stays open and messages flow both ways (SSE:
server to client only). They share the session model, message log and limits of ADR 0024. This ADR fixes their transports, ports,
file sections, protocol rules and limits.

## Options considered

WebSocket:

1. **A third-party WebSocket library.** Rejected: `ClientWebSocket` covers the need, adds no dependency and works under Native AOT.
2. **`ClientWebSocket` (chosen).**

Socket.IO:

1. **An existing Socket.IO client package.** Rejected: the .NET clients serialize with reflection-based JSON, which Native AOT forbids,
   and they add a dependency for a small protocol.
2. **An in-house codec in Core over `IWebSocketConnector` (chosen).** Packets are text, parsed with `JsonDocument` and written with
   `Utf8JsonWriter`.

MQTT:

1. **An in-house MQTT codec.** Rejected: the spike shows MQTTnet works under Native AOT, so a codec buys nothing.
2. **`MQTTnet` 5.x (chosen).** Spike result: 5.2.0.1603, MIT, 0 IL2xxx/IL3xxx warnings, connect with 3.1.1 and 5.0, subscribe and
   publish at QoS 0 and 1 verified in an AOT exe, no `rd.xml`; adds about 4.7 MiB to the exe. TLS (`mqtts`) was not covered by the
   spike and is checked by the implementing card.

## Native AOT notes

No reflection. `ClientWebSocket`, `HttpClient` and `SocketsHttpHandler` are AOT-safe. Socket.IO packets and options are read with
`JsonDocument` and written with `Utf8JsonWriter`; no serializer over arbitrary types. MQTTnet is the only new package (pinned in
`Directory.Packages.props` by the adapter card); any IL2xxx or IL3xxx warning fails the card.

## Decision

### Layers

- Ports and sessions live in `Yaapic.Core.Realtime` (pure, tested with fakes); adapters in `Yaapic.Infrastructure.Realtime`.
- Ports: `IWebSocketConnector` -> `IWebSocketConnection`, `ISseConnector` -> `ISseStream`, `IMqttConnector` -> `IMqttConnection`.
- Socket.IO is Core code over `IWebSocketConnector`.
- A failed connect throws `RealtimeConnectException` (message, optional HTTP status).

### Common rules

- Connect timeout: `Settings.TimeoutSeconds`, or 30 s when 0.
- States: `Disconnected`, `Connecting`, `Connected`, `Disconnecting`.
- System lines: "Connected to {0} in {1} ms", "Disconnected", "Connection lost: {0}", "Could not connect: {0}".
- No automatic reconnection.
- Limits: log of 5 000 messages per tab, 1 MiB of payload kept per message (ADR 0024).

### WebSocket

- **Transport.** `ClientWebSocket.ConnectAsync(uri, HttpMessageInvoker, ct)` over a `SocketsHttpHandler` per connection (client
  certificate added when the provider finds one), HTTP/1.1 upgrade only, `KeepAliveInterval` 30 s, `CollectHttpResponseDetails` on
  (a refused handshake reports "Server answered {status}").
- **URL.** `ws://` or `wss://`; `http://` and `https://` are converted.
- **Headers.** Set with `SetRequestHeader`, except `Host`, `Connection`, `Upgrade` and `Sec-WebSocket-*` (skipped with a system
  line).
- **Options.** `subprotocols` (comma-separated text); the negotiated one is shown in the connected line.
- **Composer.** One message (`message`) with a format (`text`, `json`, `base64`).
- **Receive.** Fragments are assembled up to 16 MiB; a bigger message closes the socket with 1009 "Message too big". Text frames that
  are not valid UTF-8 are logged as binary.
- **Close.** Disconnect sends 1000 "Normal closure"; a server close logs "Closed by the server: {code} {reason}".
- **File.** `websocket: { subprotocols: "chat, json", message: |, messageFormat: json }`.

### SSE

- **Request.** `HttpClient` GET with `Accept: text/event-stream` and `Cache-Control: no-cache`, `ResponseHeadersRead`; the connect
  timeout covers the headers only.
- **Failure.** A non-2xx status or a content type other than `text/event-stream` fails with "Server answered {status} {reason}", and
  the first 4 KiB of the body is logged as a system line.
- **Parsing.** WHATWG event-stream rules: UTF-8, optional BOM, CR, LF or CRLF line ends, fields `data`, `event`, `id` and `retry`,
  comments ignored, an event dispatched on a blank line, data lines joined with `\n`.
- **Messages.** Each event is a `Received` message labelled with its type (default `message`); the payload is the data and the id is
  shown in the detail. An event over 1 MiB of data is truncated.
- **Resume.** The last id is sent as `Last-Event-ID` on the next manual connect of the same tab.
- **End of stream.** "Stream ended by the server".
- **No options, no file section.**

### Socket.IO

- **Protocol.** Socket.IO v5 over Engine.IO v4, WebSocket transport only (no HTTP long-polling, no upgrade).
- **Endpoint.** URL `http(s)` or `ws(s)`; the endpoint is `{ws|wss}://{host}{path}?EIO=4&transport=websocket` plus the request query
  parameters.
- **Options.** `path` (default `/socket.io/`), `namespace` (default `/`), `auth` (JSON object text sent in the CONNECT packet,
  optional); composer `event`, `args` (JSON text: an array is the argument list, any other value is one argument, blank is none),
  `ack` (bool).
- **Handshake.** Read the Engine.IO open packet `0{...}` (`sid`, `pingInterval`, `pingTimeout`, `maxPayload`), send `40` (with `{ns},`
  when the namespace is not `/`, then the auth JSON), wait for `40...` (connected) or `44...` (connect error, its `message` shown).
- **Keep-alive.** Engine.IO ping `2` is answered `3`; no ping within `pingInterval + pingTimeout` ends with "Connection lost: ping
  timeout".
- **Events.** `42` packets are logged with the event name as label and the arguments as a JSON array. An emit with `ack` gets an id
  (1, 2, ...) and its `43` answer is logged as "ack {id}". A server event asking for an ack is answered `43{id}[]` automatically.
- **Binary.** Packets `45` and `46` are logged as "Binary Socket.IO packets are not supported" and ignored.
- **Close.** Disconnect sends `41` then closes the WebSocket with 1000; a server `41` logs "Disconnected by the server".
- **File.** `socketio: { path: /socket.io/, namespace: /, auth: |, event: chat, args: |, ack: false }` (defaults omitted).

### MQTT

- **Package.** `MQTTnet` 5.x, version pinned from the spike (5.2.0.1603). Protocol versions 3.1.1 (default) and 5.0.
- **URL.** `mqtt://host[:1883]` or `mqtts://host[:8883]`; `tcp://` and `ssl://` are accepted as aliases; the path is ignored.
- **Options.** `clientId` (blank: `yaapic-` plus 8 random hex characters per connect), `username`, `password` (variables allowed, so
  `{{secret}}` works), `version` (`3.1.1`, `5.0`), `keepAliveSeconds` (0 to 65 535, default 60), `cleanSession` (default true),
  `subscriptions` (each `topic`, `qos` 0 to 2, `enabled`); composer `topic`, `payload`, `payloadFormat`, `qos`, `retain`.
- **Subscriptions.** After connect every enabled subscription is subscribed; toggling one while connected subscribes or unsubscribes
  at once.
- **Messages.** Received messages are labelled with the topic; the detail shows QoS and retain.
- **File.** `mqtt: { clientId: "", username: "", password: "", version: "3.1.1", keepAliveSeconds: 60, cleanSession: true,
  subscriptions: [ { topic: "sensors/#", qos: 0, enabled: true } ], topic: "", payload: |, payloadFormat: text, qos: 0, retain: false }`
  (defaults omitted).

### Out of scope

Automatic reconnection, HTTP long-polling and binary packets for Socket.IO, MQTT will messages and MQTT 5 properties, SSE options.
