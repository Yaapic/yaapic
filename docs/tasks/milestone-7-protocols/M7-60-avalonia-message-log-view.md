# M7-60: Avalonia: message log view

Status: todo
Platform: unix
Depends on: M7-52, M7-53

## Goal

The Avalonia `MessageLogView`, matching the WinUI control of M7-53.

## Design decisions

- Read first: M7-53 (layout, icons, scrolling rule), M7-41; `src/Yaapic.App.Avalonia/Views/ConsolePanelView.axaml` (filters, list, search),
  `CodeEditorView.axaml`, the request/response `GridSplitter` of M1-54.
- `src/Yaapic.App.Avalonia/Views/MessageLogView.axaml(.cs)`: toolbar (filters, search, counts, Clear), a virtualized list
  (`ListBox` with `VirtualizingStackPanel`) with the same row content, auto-scroll while `FollowNewest` (turned off when the user scrolls up,
  on again at the end), a splitter, the detail (read-only code editor with JSON highlighting or the hex dump, details pairs, truncated note,
  Copy). Compiled bindings; code-behind forwards events only.

## Out of scope

Placing it in the editor (M7-61).

## Acceptance criteria

- [ ] AOT publish of `Yaapic.App.Avalonia` for the host RID: 0 IL2xxx/IL3xxx warnings; the exe starts and exits cleanly.
- [ ] Runtime check on macOS or Linux (6 000 messages, filters, search, detail); if not possible, say so in Notes and tick only the build and
  AOT items.
- [ ] 0 warnings, all tests green.

## Suggested commit message

`feat(avalonia): add the message log view`
