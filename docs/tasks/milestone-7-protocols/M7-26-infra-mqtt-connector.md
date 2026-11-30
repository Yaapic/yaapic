# M7-26: Infrastructure: MQTT connector (MQTTnet)

Status: done
Platform: any
Depends on: M7-02, M7-25

## Goal

`IMqttConnector` over MQTTnet (ADR 0026, "MQTT"; package and version from `docs/spikes/m7-protocols.md`).

## Design decisions

- Read first: `docs/spikes/m7-protocols.md` (version, API notes; **if the spike rejected MQTTnet, stop: this card is `blocked` until the
  replacement cards exist**), ADR 0026, M7-25 (port), M7-19 (`RealtimeHandlerFactory`: how the client certificate is found),
  `docs/dependencies.md`, `Directory.Packages.props`.
- Add `MQTTnet` (pinned version from the spike) to `Directory.Packages.props` and `Yaapic.Infrastructure.csproj`; list it in
  `docs/dependencies.md` (license, why, AOT result of the spike).
- `src/Yaapic.Infrastructure/Realtime/MqttNetConnector.cs`, constructor `(IClientCertificateProvider certificates)`:
  - Options: TCP server host and port, client id, credentials when a username is set, protocol version `V311` or `V500`, keep-alive
    period, clean session (3.1.1) or clean start (5.0), connect timeout; TLS when `UseTls` with the client certificate found for
    `DisplayUrl` (lookup error -> `RealtimeConnectException`), system certificate validation.
  - Connect result not `Success` -> `RealtimeConnectException("The broker refused the connection: {resultCode} {reason}")`; socket
    errors and timeout -> `RealtimeConnectException(message)`.
  - The connection maps MQTTnet's received-message event to `MessageReceived` (payload copied to a `byte[]`), the disconnected event
    (when not caused by `DisconnectAsync`) to `Disconnected` with its reason, subscribe results to the granted QoS (-1 when the result
    code is a failure), publish with QoS and retain; `DisposeAsync` disconnects when connected and disposes the client.
- No automatic reconnection (do not use a managed client).

## Out of scope

The session (M7-25), composition (M7-52).

## Acceptance criteria

- [x] Tests in `Yaapic.Infrastructure.Tests/Realtime/` against an in-process `MQTTnet.Server` broker on a free loopback port (test-only
  package reference): connect 3.1.1 and 5.0, credentials accepted and refused (broker validation callback), subscribe and receive own
  publish QoS 0 and 1, retained message received on subscribe, unsubscribe stops delivery, broker stop raises `Disconnected`, connect to a
  closed port fails; AOT publish of `Yaapic.App.WinUI` still has 0 IL2xxx/IL3xxx warnings.
- [x] Architecture tests green, 0 warnings, XML docs, all tests green; no port left open.

## Suggested commit message

`feat(infrastructure): connect to MQTT brokers with MQTTnet`
