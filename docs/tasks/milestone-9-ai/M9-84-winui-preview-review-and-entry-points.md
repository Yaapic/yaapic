# M9-84: WinUI: preview and review dialogs, editor entry points

Status: done
Platform: windows
Depends on: M9-83

## Goal

The WinUI outbound preview dialog, the proposal review dialog, the "New request from description..." dialog and the quick action buttons
in the editors (ADR 0035, ADR 0036 "Preview").

## Design decisions

- Read first: M9-79, M9-80; the response diff view of ADR 0015 (`Presentation/DiffMap.cs`, the diff rows template) reused for every diff;
  the tab strip "+" menu, the response panel toolbar, the Scripts tab toolbar, `FolderSettingsDialog.xaml`.
- `Views/AiPreviewDialog.xaml(.cs)` (`ContentDialog`, implements the WinUI side of `IAssistantDialogs.ShowPreviewAsync`): `HeaderText`,
  a list of parts (checkbox with title and redaction count, expander with the read-only text in the code editor), expanders for the
  system prompt and history count, `SummaryText`, buttons "Send" (primary) and "Cancel".
- `Views/ProposalReviewDialog.xaml(.cs)`: request (field list with diff rows per field, unknown variables, notes; "Open as new tab",
  "Apply to the active request"), script (diff rows, warnings; "Replace", "Append"), documentation (diff rows or rendered text; "Apply",
  "Copy"); "Cancel".
- `Views/NewRequestFromTextDialog.xaml(.cs)`: multi-line text box, hint "Describe the request, or paste a cURL command or documentation.",
  "Generate", local-conversion message.
- Entry points, visible only when `IsAiReady`: "Explain" in the response panel toolbar (and on the send error banner), "Generate tests" in
  the Scripts tab toolbar, "Write description" in the folder settings dialog, "New request from description..." in the tab strip "+" menu.

## Out of scope

Avalonia (M9-87).

## Acceptance criteria

- [x] AOT publish of `Yaapic.App.WinUI`: 0 IL2xxx/IL3xxx warnings; the exe starts.
- [~] Runtime check: with the assistant off none of the entry points is visible; with it on (local server if available): Explain shows the
  preview with the request and response parts and masked Authorization; unticking a part changes the summary; a test proposal is reviewed
  and appended (tab dirty, no send, no script run); a cURL paste opens a tab with the local message; record anything not run in Notes.
- [x] 0 warnings, all tests green.

## Suggested commit message

`feat(winui): add the AI preview, review and entry points`

## Notes

- AOT publish: 0 IL2xxx/IL3xxx warnings; the exe started and ran 8 s, then was stopped (publish output deleted).
- Runtime check not run interactively (no UI automation in this session; no real API or key used): entry points hidden with the assistant off,
  Explain preview (request and response parts, masked Authorization, unticking changes the summary), review and append of a test proposal
  (tab dirty, no send, no script run), cURL paste opening a tab with the local message, and the Write description flow inside the folder
  settings dialog remain to be checked in M9-88.
- `WinUIAssistantDialogs` implements `IAssistantDialogs` and is assigned to `shell.AssistantDialogs.Target` when the window gets its view model.
- Dialogs opened from another dialog go through `WinUIDialogService.NestedAsync`; `FolderSettingsDialog` is now suspendable (like the AI settings
  dialog) so the preview of "Write description" can show over it. A dialog that closes itself before the preview (New request from description)
  publishes `WinUIDialogService.Closing`, which the next dialog awaits.
- The "Your text" expander of the preview shows the typed message, so everything sent is visible. Review dialog buttons: primary and secondary are
  the two apply actions (Copy keeps the dialog open), the close button is Cancel; documentation is shown as a diff only.
- "New request from description..." is in the tab strip "+" dropdown menu (after a separator); the hint text keeps the existing wording.
- Strings added: `ai.preview.title/system`, `ai.review.title/openAsNew/applyToActive/replace/append/apply`, `ai.generate.generate` (en and fr).
