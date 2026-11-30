# M7-23: Core: Engine.IO and Socket.IO packet codec

Status: todo
Platform: any
Depends on: M7-04

## Goal

Encode and decode Engine.IO v4 and Socket.IO v5 text packets, and build the Engine.IO WebSocket URL (ADR 0026, "Socket.IO").

## Design decisions

- Read first: ADR 0026; the protocol documents `socketio/engine.io-protocol` (v4) and `socketio/socket.io-protocol` (v5), sections on
  packet encoding.
- `src/Yaapic.Core/Realtime/SocketIo/`:
  - `EngineIoPacketType` enum: `Open` (0), `Close` (1), `Ping` (2), `Pong` (3), `Message` (4), `Upgrade` (5), `Noop` (6).
    `EngineIoPacket(EngineIoPacketType Type, string Data)`; `static bool TryParse(string text, out EngineIoPacket packet)` (first char
    a digit 0 to 6, rest is data); `string Format()`.
  - `EngineIoOpen(string Sid, int PingIntervalMs, int PingTimeoutMs, int MaxPayload)`; `static bool TryParse(string json, out ...)`.
  - `SocketIoPacketType` enum: `Connect` (0), `Disconnect` (1), `Event` (2), `Ack` (3), `ConnectError` (4), `BinaryEvent` (5),
    `BinaryAck` (6). `SocketIoPacket(SocketIoPacketType Type, string Namespace, int? Id, string? DataJson, int Attachments)`.
  - `SocketIoCodec.TryDecode(string engineMessageData, out SocketIoPacket packet, out string? error)`: `<type>[<attachments>-][<nsp>,]
    [<id>][<json>]`; the namespace is present when the next char is `/` (read up to `,`), default `/`; the id is the run of digits that
    follows; the rest, when not empty, must parse as JSON (validated with `JsonDocument`, kept as text). `string Encode(SocketIoPacket p)`
    (namespace written only when not `/`, followed by `,`; attachments only for binary types).
  - `SocketIoCodec.EventName(string dataJson)` and `EventArgs(string dataJson)`: the first array element (must be a string) and the rest
    as a compact JSON array. `BuildEventData(string name, string argsText)`: `argsText` trimmed empty -> `["name"]`; a JSON array ->
    `["name", ...elements]`; any other JSON value -> `["name", value]`; invalid JSON -> error "The arguments are not valid JSON: {0}".
  - `SocketIoUrl.Build(Uri url, string path, IReadOnlyList<KeyValueEntry> query)`: scheme `http`/`ws` -> `ws`, `https`/`wss` -> `wss`;
    path from the option (leading and trailing `/` ensured; default `/socket.io/`) replacing the URL path; query = the URL's own query
    plus `query` entries plus `EIO=4&transport=websocket` (percent-encoded).
- Strings (EN and FR): the error above.

## Out of scope

The session (M7-24).

## Acceptance criteria

- [ ] Tests in `Yaapic.Core.Tests/Realtime/SocketIo/`: Engine.IO parse and format for each type; the open packet; Socket.IO decode and
  encode of the protocol document examples (`0`, `0/admin,{"token":"x"}`, `2["hello",1]`, `2/admin,12["a"]`, `3/admin,12["b"]`,
  `4{"message":"Not authorized"}`, `51-["upload",{"_placeholder":true,"num":0}]`), invalid packets rejected with an error;
  `EventName`/`EventArgs`; `BuildEventData` for empty, array, object, string and invalid args; URL building for the four schemes, custom
  path, existing query.
- [ ] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(core): encode and decode Socket.IO packets`
