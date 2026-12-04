# M9-86: Avalonia: assistant panel

Status: todo
Platform: unix
Depends on: M9-85, M9-83

## Goal

The Avalonia `AssistantPanelView` docked right of the request tabs, matching the WinUI panel of M9-83.

## Design decisions

- Read first: M9-83 (layout, scrolling rule, accessibility), M9-78, M9-80; `src/Yaapic.App.Avalonia/MainWindow.axaml` (main grid,
  `GridSplitter`, remembered pane widths), `Views/ConsolePanelView.axaml`, `Views/CodeEditorView.axaml`, `Views/MessageLogView.axaml`.
- `MainWindow.axaml`: third column with a `GridSplitter` bound to `IsAssistantVisible` and `PaneWidths.Assistant`; the "Assistant"
  toolbar button and the `KeyBinding` Ctrl+Shift+I (Cmd+Shift+I on macOS, `KeyModifiers.Meta`).
- `Views/AssistantPanelView.axaml(.cs)`: same content as M9-83 (`ItemsControl` in a `ScrollViewer` with virtualization, selectable
  text, read-only code blocks with Copy, proposal cards, chips, input with Ctrl/Cmd+Enter, Send/Stop, status).
- Compiled bindings; code-behind forwards events only (scroll position).

## Out of scope

Preview/review windows and editor buttons (M9-87).

## Acceptance criteria

- [ ] AOT publish of `Yaapic.App.Avalonia` for the host RID: 0 IL2xxx/IL3xxx warnings; the exe starts and exits cleanly.
- [ ] Runtime check on macOS or Linux (same steps as M9-83); if not possible, say so in Notes and tick only the build and AOT items.
- [ ] 0 warnings, all tests green.

## Suggested commit message

`feat(avalonia): add the assistant panel`
