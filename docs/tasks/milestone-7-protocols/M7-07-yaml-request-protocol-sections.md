# M7-07: YAML request serializer: protocol sections

Status: done
Platform: any
Depends on: M7-06

## Goal

Request files save and load the protocol and its options (ADR 0024, "File format"; sections in ADRs 0026 and 0027).

## Design decisions

- Read first: ADRs 0024, 0026, 0027; `src/Yaapic.Infrastructure/Storage/RequestFileDto.cs`, `RequestYamlSerializer.cs`,
  `JwtAwsMapper.cs` (a mapper per section), `docs/file-format.md` ("Request file").
- DTOs (`[YamlObject(NamingConvention.LowerCamelCase)]`): `RequestFileDto.Protocol` (string), `Websocket` (`WebSocketDto`:
  `subprotocols`, `message`, `messageFormat`), `Socketio` (`SocketIoDto`: `path`, `namespace`, `auth`, `event`, `args`, `ack`),
  `Mqtt` (`MqttDto`: `clientId`, `username`, `password`, `version`, `keepAliveSeconds`, `cleanSession`, `subscriptions` (list of
  `topic`, `qos`, `enabled`), `topic`, `payload`, `payloadFormat`, `qos`, `retain`), `Grpc` (`GrpcDto`: `source`, `protoFiles`,
  `importPaths`, `method`, `message`). Multi-line texts (`message`, `auth`, `args`, `payload`, gRPC `message`) use the literal block
  style already used for scripts and bodies (`ScriptSourceText`/`ScriptSourceFormatter`).
- New `ProtocolMapper` (internal static): domain <-> DTO. Text values: protocols `websocket`, `sse`, `socketio`, `mqtt`, `grpc`;
  formats `text`, `json`, `base64`; MQTT versions `3.1.1`, `5.0`; gRPC sources `reflection`, `files`.
- Writing: the serializer saves `definition.Normalized()`. `protocol` only when not HTTP; for a non-HTTP request `method`, `body` and
  the `followRedirects`/`httpVersion` settings are not written. Default option values are omitted (as listed in ADRs 0026 and 0027);
  an options section whose values are all defaults is omitted.
- Reading: missing `protocol` = HTTP; unknown `protocol` text = HTTP and the request loads (no exception), the other sections then
  ignored. Out-of-range numbers (`qos`, `keepAliveSeconds`) are clamped. A missing section gives the protocol's `Default`.
- Round trip is exact for every protocol (load(save(x)) is equivalent to `x.Normalized()`).
- `docs/file-format.md`: "Protocol requests (milestone 7)" section with one example per protocol.

## Out of scope

The GraphQL body (M7-11), the history file (protocol sessions are not recorded).

## Acceptance criteria

- [x] Tests in `Yaapic.Infrastructure.Tests/Storage/`: round trip of each protocol with non-default options; defaults omitted (exact YAML
  text for a WebSocket request); HTTP files byte-identical to before (existing fixtures unchanged); unknown protocol loads as HTTP;
  clamping; multi-line texts as literal blocks; the other protocols' options are not written.
- [x] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(storage): save protocol requests in request files`
