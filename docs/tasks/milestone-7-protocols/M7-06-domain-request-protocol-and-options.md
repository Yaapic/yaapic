# M7-06: Domain: request protocol and protocol options

Status: done
Platform: any
Depends on: M7-01

## Goal

`HttpRequestDefinition` knows its protocol and carries the options of WebSocket, Socket.IO, MQTT and gRPC requests (ADR 0024,
"One saved request type"; shapes in ADRs 0026 and 0027).

## Design decisions

- Read first: ADRs 0024, 0026, 0027; `src/Yaapic.Domain/Http/HttpRequestDefinition.cs`, `RequestBody.cs` (value equality over lists),
  `KeyValueEntry.cs`.
- `src/Yaapic.Domain/Http/`:
  - `RequestProtocol` enum: `Http`, `WebSocket`, `Sse`, `SocketIo`, `Mqtt`, `Grpc`.
  - `MessageFormat` enum: `Text`, `Json`, `Base64`.
  - `WebSocketOptions(string Subprotocols, string Message, MessageFormat MessageFormat)`; `static Default` = `("", "", Text)`.
  - `SocketIoOptions(string Path, string Namespace, string Auth, string Event, string Args, bool Ack)`; `Default` =
    `("/socket.io/", "/", "", "", "", false)`.
  - `MqttVersion` enum: `V311`, `V500`. `MqttSubscription(string Topic, int Qos, bool Enabled)` (`Qos` 0 to 2, else
    `ArgumentOutOfRangeException`).
  - `MqttOptions(string ClientId, string Username, string Password, MqttVersion Version, int KeepAliveSeconds, bool CleanSession,
    IReadOnlyList<MqttSubscription> Subscriptions, string Topic, string Payload, MessageFormat PayloadFormat, int Qos, bool Retain)`;
    `Default` = `("", "", "", V311, 60, true, [], "", "", Text, 0, false)`; `KeepAliveSeconds` 0 to 65 535 and `Qos` 0 to 2 checked;
    `Equals`/`GetHashCode` compare `Subscriptions` by sequence.
  - `GrpcSchemaSource` enum: `Reflection`, `Files`. `GrpcOptions(GrpcSchemaSource Source, IReadOnlyList<string> ProtoFiles,
    IReadOnlyList<string> ImportPaths, string Method, string Message)`; `Default` = `(Reflection, [], [], "", "")`; list equality by
    sequence.
- `HttpRequestDefinition` gains init-only members with defaults so every existing constructor call compiles unchanged:
  `RequestProtocol Protocol { get; init; } = RequestProtocol.Http`, `WebSocketOptions? WebSocket`, `SocketIoOptions? SocketIo`,
  `MqttOptions? Mqtt`, `GrpcOptions? Grpc` (all `{ get; init; }`, null by default). `IsEquivalentTo` compares them too.
  - `static HttpRequestDefinition Create(string name, RequestProtocol protocol)`: like `Create(name)`, sets `Protocol` and the matching
    `Default` options (none for `Http` and `Sse`).
  - `HttpRequestDefinition Normalized()`: returns a copy whose options of the other protocols are null and whose options of the
    current protocol are the `Default` when null (used before saving, ADR 0024: only the current protocol's options are saved).
- `RequestProtocolExtensions`: `string Badge(this RequestProtocol p)` = `""` for `Http`, `WS`, `SSE`, `SIO`, `MQTT`, `gRPC`;
  `bool IsSessionBased(this RequestProtocol p)` = true for `WebSocket`, `Sse`, `SocketIo`, `Mqtt`;
  `string DisplayName(this RequestProtocol p)` = "HTTP", "WebSocket", "SSE", "Socket.IO", "MQTT", "gRPC" (product names, not localized).

## Out of scope

YAML (M7-07), view models.

## Acceptance criteria

- [x] Tests in `Yaapic.Domain.Tests/Http/`: defaults; `Create(name, protocol)` for each protocol; range checks; `IsEquivalentTo` true for
  equal copies with distinct list instances and false for each changed option; `Normalized()` drops the other protocols' options and
  fills missing ones; `Badge`; existing domain tests unchanged and green.
- [x] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(domain): add request protocols and protocol options`
