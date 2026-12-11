# M9-83: WinUI: assistant panel

Status: done
Platform: windows
Depends on: M9-82

## Goal

`AssistantPanelView`, the right-docked panel of the main window rendering `AssistantPanelViewModel` (ADR 0035, "Assistant panel").

## Design decisions

- Read first: ADR 0035, M9-78, M9-80; `MainWindow.xaml` (main area grid, the sidebar splitter and remembered width of the resizable
  panes), `Views/ConsolePanelView.xaml` (list style), `Views/CodeEditorView.xaml` (read-only code blocks), `Views/MessageLogView.xaml`
  (auto-scroll rule).
- `MainWindow.xaml`: a third column right of the request tabs with a splitter, bound to `IsAssistantVisible` and
  `PaneWidths.Assistant` (saved on drag end, as the other panes); an "Assistant" toolbar button (sparkle glyph from Segoe Fluent Icons,
  tooltip "Assistant (Ctrl+Shift+I)") and the `KeyboardAccelerator` Ctrl+Shift+I.
- `Views/AssistantPanelView.xaml(.cs)`: header (title, `ProviderText` muted, New conversation, Settings, Close); when not ready, the
  `NotReadyText` and "Set up..." only; otherwise the entries list (`ItemsRepeater` in a `ScrollViewer`; user entries right-aligned in the
  subtle fill, assistant entries left; text segments as selectable `TextBlock`; code segments in a read-only code editor sized to
  content with Copy; proposal cards as a bordered card with title and "Review..."; system lines muted italic; streaming entry with a
  progress ring; Retry button with countdown), context chips (`ItemsRepeater` of removable chips), the input (`TextBox`
  `AcceptsReturn`, Ctrl+Enter sends), Send/Stop (one button swaps), `StatusText` muted.
- Auto-scroll to the newest entry while streaming unless the user scrolled up (same rule as the message log).
- Focus goes to the input when the panel opens; accessible names on every button; each entry's accessible name is its text.

## Out of scope

Preview/review dialogs and editor buttons (M9-84).

## Acceptance criteria

- [x] AOT publish of `Yaapic.App.WinUI`: 0 IL2xxx/IL3xxx warnings; the exe starts.
- [~] Runtime check with the assistant off (panel shows the off text, nothing sent) and, if a local Ollama or LM Studio is available,
  on: stream an answer, stop it, see a proposal card, resize and reopen (width kept); record anything not run in Notes.
- [x] 0 warnings, all tests green.

## Suggested commit message

`feat(winui): add the assistant panel`

## Notes

- AOT publish: 0 IL2xxx/IL3xxx warnings; the exe started and ran 8 s, then was stopped (publish output deleted).
- Runtime check not run interactively (no UI automation in this session; no real API or key used): off text, streaming, Stop, proposal card,
  resize and reopen (width kept), focus on open and accessible names remain to be checked in M9-88.
- `AssistantDialogs.Target` is not set here: this card needs no dialog of its own (Copy goes through the host's clipboard fallback).
  M9-84 must implement `IAssistantDialogs` (preview and review dialogs, `WinUIDialogService.NestedAsync`) and assign it to `shell.AssistantDialogs.Target`;
  until then a preview counts as cancelled and a Review click does nothing.
- Not in the view: a control for `IncludeActiveRequest` (chips already remove the active request for one message).
- Toolbar glyph is the FluentIcons `Sparkle` icon, as the other toolbar buttons use FluentIcons.
- 16 `ai.panel.*` labels added to both catalogues.
