# M7-53: WinUI: message log view

Status: done
Platform: windows
Depends on: M7-52

## Goal

`MessageLogView`, the shared WinUI control that renders a `MessageLogViewModel` in the response area of every protocol tab.

## Design decisions

- Read first: M7-41 (members, strings); `Views/ConsolePanelView.xaml` (filter chips, list, search box, the style to follow),
  `Views/ResponsePanelView.xaml` (tabs, code editor for the body), `Views/CodeEditorView.xaml`, the `ListMap` helper and `BrushMap`.
- `Views/MessageLogView.xaml(.cs)`, two rows split by a draggable splitter (as the request/response splitter, M1-46):
  1. Toolbar: filter chips All/Sent/Received/System, search box, `CountText`, `DroppedText` (muted), Clear button. List: one line per row:
     direction icon (Sent: arrow up in the accent brush; Received: arrow down in the ok brush; System: info dot in the muted brush), time
     (code font), label (bold, empty for none), preview (ellipsis), size; a "truncated" glyph with a tooltip when `IsTruncated`.
     Auto-scrolls to the last row while `FollowNewest`; scrolling up turns `FollowNewest` off, reaching the end turns it on.
  2. Detail of the selection: the code editor read-only with `SelectedText` (JSON highlighting when it parses) or `SelectedHex`, the
     details pairs, `SelectedTruncatedText`, Copy button.
- Code-behind forwards events only (scroll position to `FollowNewest`).

## Out of scope

Placing it in the editor (M7-54).

## Acceptance criteria

- [x] AOT publish of `Yaapic.App.WinUI`: 0 IL2xxx/IL3xxx warnings; the exe starts.
- [ ] Runtime check with a debug-only sample (or after M7-55): 6 000 messages scroll smoothly, filters and search work, the detail shows JSON,
  hex and the truncated note; record anything not run in Notes.
- [x] 0 warnings, all tests green.

## Suggested commit message

`feat(winui): add the message log view`

## Notes

- AOT publish of `Yaapic.App.WinUI` (win-x64): no IL2xxx/IL3xxx warnings, the exe started and stayed alive for 8 s.
- Not run: the 6 000-message runtime check (no sample host yet; to do with M7-55 or M7-72). The view is not placed in the editor yet (M7-54).
- M7-72 drove the message log in the WebSocket, SSE, Socket.IO, MQTT and gRPC tabs of the Native AOT build: rows, direction icons, row selection and the JSON detail with highlighting are fine (see `docs/screenshots/m7/README.md`). The 6 000-message scroll, the filters, the search and the hex and truncated-text details were not driven, so the runtime box stays open. M7-72 fixed the clipped Clear button and the class-name accessible name of the rows.
