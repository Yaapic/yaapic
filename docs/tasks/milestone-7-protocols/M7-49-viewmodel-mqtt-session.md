# M7-49: ViewModel: MQTT session

Status: todo
Platform: any
Depends on: M7-25, M7-47

## Goal

The MQTT session view model: connection options, subscriptions, publish composer (ADR 0026, "MQTT").

## Design decisions

- Read first: ADR 0026; M7-25 (`MqttTarget`, `MqttSession`), M7-47 (shared behaviour).
- `src/Yaapic.ViewModels/Protocols/`:
  - `MqttSubscriptionRowViewModel`: `Topic`, `Qos` (0 to 2), `Enabled`; `ToSubscription()`.
  - `MqttSessionViewModel(RequestEditorViewModel editor, IMqttConnector connector, TimeProvider time, IDialogService dialogs)`:
    connection options `ClientId`, `Username`, `Password`, `Version` (+ `static Versions`: "3.1.1", "5.0"), `KeepAliveSeconds`,
    `CleanSession`; `Subscriptions` (`ObservableCollection<MqttSubscriptionRowViewModel>`) with `AddSubscriptionCommand` (empty row, QoS 0,
    enabled) and `RemoveSubscriptionCommand(row)`; toggling `Enabled`, or editing the topic or QoS of an enabled row then leaving it, while
    connected calls `SetSubscriptionAsync` (unsubscribe the old topic first when it changed); publish composer `Topic`, `Payload`,
    `PayloadFormat`, `Qos`, `Retain`, `ComposerError`, `PublishCommand` (enabled when connected).
  - Connect: `MqttTarget.Resolve(editor.ToDefinition() with this view model's options, editor.CurrentVariables())`; an error is logged
    "Could not connect: {0}"; otherwise `MqttSession.ConnectAsync` with the enabled subscriptions (topics variable-resolved).
  - Publish: variables resolved in topic and payload, then `PublishAsync`; errors to `ComposerError`.
  - `ApplyTo`/`Load` map `MqttOptions`; edits raise `Changed`. `ProtocolSessionFactory` gets the `Mqtt` case.
- Strings (EN and FR): `mqtt.connection` "Connection", `mqtt.clientId` "Client id", `mqtt.clientIdHint` "Leave empty for a random id",
  `mqtt.username` "Username", `mqtt.password` "Password", `mqtt.version` "MQTT version", `mqtt.keepAlive` "Keep alive (s)",
  `mqtt.cleanSession` "Clean session", `mqtt.subscriptions` "Subscriptions", `mqtt.addSubscription` "Add subscription", `mqtt.topic` "Topic",
  `mqtt.qos` "QoS", `mqtt.retain` "Retain", `mqtt.publish` "Publish", `mqtt.payload` "Payload".

## Out of scope

Views (M7-56, M7-63).

## Acceptance criteria

- [ ] Tests with `FakeMqttConnector`: connect with the resolved request (client id, credentials, version); enabled subscriptions subscribed;
  add, remove and toggle while connected; topic change resubscribes; publish validation and success; options round trip; incoming messages
  in `Log`; invalid URL logged.
- [ ] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(viewmodels): add the MQTT session`
