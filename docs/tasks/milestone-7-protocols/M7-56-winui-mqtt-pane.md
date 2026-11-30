# M7-56: WinUI: MQTT pane

Status: todo
Platform: windows
Depends on: M7-53, M7-54

## Goal

The request-side tabs of MQTT requests (ADR 0026, "MQTT").

## Design decisions

- Read first: M7-49 (members, strings), M7-54 (placeholders), `Views/KeyValueEditorView.xaml` (row editing style to follow for the
  subscriptions table).
- `Publish` tab: `Topic`, `Payload` (code editor, JSON highlighting when the format is JSON), format `ComboBox`, QoS `ComboBox` (0, 1, 2),
  `Retain` `CheckBox`, **Publish** (Ctrl+Enter), `ComposerError`.
- `Subscriptions` tab: a table (enabled `CheckBox`, topic `TextBox`, QoS `ComboBox`, remove button) and **Add subscription**.
- `Connection` tab: `ClientId` with its hint, `Username`, `Password` (`PasswordBox` with a reveal button, like the Basic auth password),
  version `ComboBox`, keep alive `NumberBox`, clean session `CheckBox`.
- `Settings` tab: the timeout only.

## Out of scope

gRPC (M7-57).

## Acceptance criteria

- [ ] AOT publish of `Yaapic.App.WinUI`: 0 IL2xxx/IL3xxx warnings; the exe starts.
- [ ] Runtime check against a local broker (for example Mosquitto or the MQTTnet test broker, started for the check and stopped after):
  connect, subscribe `test/#`, publish to `test/a`, see it in the log with topic and QoS, toggle the subscription off and see nothing more.
  Record anything not run in Notes.
- [ ] 0 warnings, all tests green.

## Suggested commit message

`feat(winui): add the MQTT pane`
