# M9-87: Avalonia: preview and review windows, editor entry points

Status: todo
Platform: unix
Depends on: M9-86, M9-84

## Goal

The Avalonia outbound preview, proposal review and "New request from description..." windows and the quick action buttons, matching
M9-84.

## Design decisions

- Read first: M9-84 (content of each dialog, entry point placement), M9-79, M9-80; `src/Yaapic.App.Avalonia/Presentation/DiffMap.cs` and
  the response diff view (diff rows reused), the tab strip "+" menu, response panel and Scripts tab toolbars, `FolderSettingsWindow.axaml`.
- `Views/AiPreviewWindow.axaml(.cs)`, `Views/ProposalReviewWindow.axaml(.cs)`, `Views/NewRequestFromTextWindow.axaml(.cs)`: modal
  windows owned by the main window (the dialog service's active window), same content and buttons as the WinUI dialogs.
- Entry points visible only when `IsAiReady`: "Explain", "Generate tests", "Write description", "New request from description...".

## Out of scope

Anything WinUI.

## Acceptance criteria

- [ ] AOT publish of `Yaapic.App.Avalonia` for the host RID: 0 IL2xxx/IL3xxx warnings; the exe starts and exits cleanly.
- [ ] Runtime check on macOS or Linux (same steps as M9-84); if not possible, say so in Notes and tick only the build and AOT items.
- [ ] 0 warnings, all tests green.

## Suggested commit message

`feat(avalonia): add the AI preview, review and entry points`
