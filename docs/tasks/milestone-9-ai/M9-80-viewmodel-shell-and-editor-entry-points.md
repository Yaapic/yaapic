# M9-80: ViewModel: shell and editor entry points

Status: todo
Platform: any
Depends on: M9-73, M9-79

## Goal

Wire the assistant into the shell and the editors: panel toggle and width, palette entries, the quick actions, and "New request from
description..." (ADR 0035, "Assistant panel", "Features").

## Design decisions

- Read first: ADR 0035, ADR 0023 (`ShellViewModel.Section`), `src/Yaapic.Core/Preferences/PaneWidths.cs` and `PaneLimits` (M6 resizable
  panes), the palette command list, `RequestEditorViewModel`, `ResponsePanelViewModel`, `FolderSettingsViewModel`, `TabsViewModel`.
- `PaneId.Assistant` and `PaneWidths.Assistant` (default 380, min 300, max 640) saved like the other panes.
- `ShellViewModel`: `Assistant` (`AssistantPanelViewModel`), `IsAssistantVisible` (= `Assistant.IsOpen` and `Section == Requests`),
  `ToggleAssistantCommand`; palette entries "Toggle assistant", "AI assistant settings...", "New request from description..." (the last
  one only while ready). `IsAiReady` mirrors the service readiness for the views.
- Quick actions (commands exposed only when `IsAiReady`; hidden otherwise, never disabled-but-visible):
  - `ResponsePanelViewModel.ExplainCommand` (a response or a failure exists): `contexts.ExplainResponse` then `Assistant.RunAsync`.
  - `RequestEditorViewModel.GenerateTestsCommand` (Scripts tab, HTTP requests): `contexts.GenerateTests`.
  - `FolderSettingsViewModel.WriteDescriptionCommand`: `contexts.DocumentFolder`, review target = that folder.
  - Panel buttons "Document this request".
  - `NewRequestFromTextViewModel` (dialog): multi-line `Text`, `GenerateCommand`: `AiRequestGenerator.TryLocal` first (opens the tab
    with `TabsViewModel.OpenAsNew`, shows "Converted locally from cURL; nothing was sent." and the notes); else `Assistant.RunAsync` with
    the generate plan.
- `IProposalTarget` implementation (`ShellProposalTarget`) over the active tab, `TabsViewModel` and the folder settings.
- Keyboard: the views bind Ctrl+Shift+I (Cmd+Shift+I) to `ToggleAssistantCommand`.

## Out of scope

Platform views (M9-82 onward).

## Acceptance criteria

- [ ] Tests: toggle and visibility per section; width saved and clamped; quick action commands are null/hidden when not ready and run the
  right plan when ready (fake provider sees the expected parts); cURL text opens a tab with zero provider calls; other text goes through
  preview; palette entries per readiness.
- [ ] Strings EN and FR; architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(viewmodels): add the assistant entry points`
