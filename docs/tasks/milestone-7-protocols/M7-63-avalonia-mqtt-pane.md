# M7-63: Avalonia: MQTT pane

Status: todo
Platform: unix
Depends on: M7-56, M7-61

## Goal

The Avalonia MQTT tabs, matching M7-56.

## Design decisions

- Read first: M7-56 (controls and order), M7-49, M7-61; `src/Yaapic.App.Avalonia/Views/KeyValueEditorView.axaml` (table style).
- Same content as M7-56: Publish (topic, payload editor, format, QoS, retain, Publish, Ctrl+Enter, error), Subscriptions (table and Add),
  Connection (client id with hint, username, password with reveal, version, keep alive, clean session), Settings (timeout). Compiled
  bindings; code-behind forwards events only.

## Out of scope

gRPC (M7-64).

## Acceptance criteria

- [ ] AOT publish of `Yaapic.App.Avalonia` for the host RID: 0 IL2xxx/IL3xxx warnings; the exe starts and exits cleanly.
- [ ] Runtime check on macOS or Linux as in M7-56; if not possible, say so in Notes and tick only the build and AOT items.
- [ ] 0 warnings, all tests green.

## Suggested commit message

`feat(avalonia): add the MQTT pane`
