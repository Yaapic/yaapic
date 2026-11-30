# M7-68: End-to-end tests: MQTT

Status: todo
Platform: any
Depends on: M7-52

## Goal

Drive MQTT requests through the real shell and the MQTTnet adapter against an in-process broker.

## Design decisions

- Read first: M7-26 (broker setup in its tests), M7-49, M7-67 (scenario style).
- `tests/Yaapic.Infrastructure.Tests/EndToEnd/Milestone7MqttEndToEndTests.cs`, an `MQTTnet.Server` broker on a free loopback port with a
  username/password check:
  - connect 3.1.1 and 5.0 with `{{mqttUser}}`/`{{mqttPassword}}` from an environment (the password a secret variable with the vault unlocked
    through the existing fixture, if the fixture used supports it; otherwise a plain variable, noted);
  - two subscriptions (`a/#` QoS 0, `b/+` QoS 1 disabled): publishing from the editor to `a/1` arrives in `Log` with topic and QoS; enabling
    `b/+` then publishing to `b/x` arrives; disabling it stops delivery;
  - a retained message published by a second broker client before connecting arrives with the retain flag;
  - wrong password shows the refusal; stopping the broker shows "Connection lost";
  - the request file on disk has the `mqtt` section with the subscriptions.
  Keep the class under 20 s.

## Out of scope

Other protocols, UI tests.

## Acceptance criteria

- [ ] The test class passes locally and in the CI configuration (loopback only); no port left open afterwards.
- [ ] Architecture tests green, 0 warnings, all tests green.

## Suggested commit message

`test: add end-to-end tests for MQTT`
