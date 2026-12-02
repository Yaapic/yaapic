# M7-62: Avalonia: WebSocket, SSE and Socket.IO panes

Status: todo
Platform: unix
Depends on: M7-55, M7-61

## Goal

The Avalonia request-side panes of WebSocket, SSE and Socket.IO requests, matching M7-55.

## Design decisions

- Read first: M7-55 (controls and order), M7-47, M7-48, M7-61; `src/Yaapic.App.Avalonia/Views/CodeEditorView.axaml`.
- Same content as M7-55: WebSocket Message tab (format, code editor, error, Send, Ctrl+Enter) and the subprotocols setting; the SSE last event
  id; Socket.IO Message tab (event, args, ack, Emit, Ctrl+Enter, error) and its settings (path, namespace, auth). Compiled bindings;
  code-behind forwards events only.

## Out of scope

MQTT (M7-63), gRPC (M7-64).

## Acceptance criteria

- [ ] AOT publish of `Yaapic.App.Avalonia` for the host RID: 0 IL2xxx/IL3xxx warnings; the exe starts and exits cleanly.
- [ ] Runtime check on macOS or Linux as in M7-55; if not possible, say so in Notes and tick only the build and AOT items.
- [ ] 0 warnings, all tests green.

## Suggested commit message

`feat(avalonia): add the WebSocket, SSE and Socket.IO panes`
