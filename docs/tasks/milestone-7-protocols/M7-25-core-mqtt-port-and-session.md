# M7-25: Core: MQTT port and session

Status: done
Platform: any
Depends on: M7-08, M7-09

## Goal

The MQTT connector port, the target built from the URL and options, and the session that connects, keeps the subscriptions, publishes
and logs incoming messages (ADR 0026, "MQTT").

## Design decisions

- Read first: ADR 0026; M7-06 (`MqttOptions`), M7-18 (state and line conventions).
- `src/Yaapic.Core/Realtime/Mqtt/`:
  - `MqttConnectRequest(string Host, int Port, bool UseTls, string ClientId, string? Username, string? Password, MqttVersion Version,
    int KeepAliveSeconds, bool CleanSession, TimeSpan ConnectTimeout, Uri DisplayUrl)`.
  - `MqttIncoming(string Topic, byte[] Payload, int Qos, bool Retain)`.
  - `IMqttConnector`: `Task<IMqttConnection> ConnectAsync(MqttConnectRequest request, CancellationToken ct)` (throws
    `RealtimeConnectException`, message includes the CONNACK reason when refused).
  - `IMqttConnection : IAsyncDisposable`: events `MessageReceived` (`MqttIncoming`) and `Disconnected` (`string` reason);
    `Task<int> SubscribeAsync(string topic, int qos, CancellationToken ct)` (granted QoS, or -1 when refused);
    `Task UnsubscribeAsync(string topic, CancellationToken ct)`; `Task PublishAsync(string topic, byte[] payload, int qos, bool retain,
    CancellationToken ct)`; `Task DisconnectAsync(CancellationToken ct)`.
  - `MqttTarget.Resolve(HttpRequestDefinition request, IVariableSource variables)` -> `(MqttConnectRequest? Request, string? Error,
    IReadOnlyList<string> Unresolved)`: variables substituted in the URL, client id, username and password; schemes `mqtt`/`tcp` (TLS off,
    default port 1883) and `mqtts`/`ssl` (TLS on, 8883), missing scheme = `mqtt`; other schemes or a bad URL -> "{0} is not a valid MQTT
    URL." (reuse `ProtocolInvalidUrl`); blank client id -> `yaapic-` + 8 lower-case hex characters from `RandomNumberGenerator`; empty
    username or password -> null; timeout as in M7-08.
  - `MqttSession : IAsyncDisposable`, constructor `(IMqttConnector connector, MessageLog log, TimeProvider time)`: `State`, `StateChanged`;
    `Task ConnectAsync(MqttConnectRequest request, IReadOnlyList<MqttSubscription> subscriptions, IReadOnlyList<string> unresolved,
    CancellationToken ct)`: connect lines as M7-18 (`DisplayUrl`, plus " (client id {0})"), then subscribe every enabled subscription,
    logging "Subscribed to {0} (QoS {1})" or "Subscription to {0} was refused"; incoming messages logged `Received`, label = topic,
    payload as text when strict UTF-8 else binary, details `qos` and `retain`; `Disconnected` event -> "Connection lost: {0}".
    `Task SetSubscriptionAsync(MqttSubscription s, CancellationToken ct)` (subscribe when enabled, else unsubscribe; only when connected).
    `Task<string?> PublishAsync(string topic, string payload, MessageFormat format, int qos, bool retain, CancellationToken ct)`: topic
    required and without `+` or `#` ("Enter a topic without wildcards."); `PayloadCodec.Encode` errors returned; logged `Sent` with label =
    topic and details. `DisconnectAsync`, `DisposeAsync` as M7-18.
- Strings (EN and FR) for every new line and error.

## Out of scope

The MQTTnet adapter (M7-26), the view model (M7-49).

## Acceptance criteria

- [x] Tests with a `FakeMqttConnector` (in `Yaapic.TestDoubles`): `MqttTarget.Resolve` for each scheme, default ports, variables, generated
  client id format, invalid URL; connect success and refusal; enabled subscriptions subscribed, disabled ones not; refused subscription line;
  toggling while connected; incoming text and binary with details; publish validation (empty topic, wildcard, invalid JSON) and success;
  connection lost; disconnect; dispose.
- [x] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(core): add the MQTT session`
