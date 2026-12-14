# M9-79: ViewModel: outbound preview and proposal review

Status: done
Platform: any
Depends on: M9-78

## Goal

The two dialogs' view models: what will be sent (with parts to untick), and the review of a proposal with its diff and the apply actions
(ADR 0035, "Proposals and review"; ADR 0036, "Preview of what will be sent").

## Design decisions

- Read first: ADR 0035, ADR 0036; M9-68, M9-75; `src/Yaapic.ViewModels/Responses/ResponseDiffViewModel.cs` and `DiffItem.cs` (diff rows
  reused as is); `TabsViewModel.OpenAsNew`; how the folder settings view model saves a description.
- `src/Yaapic.ViewModels/Ai/AiOutboundPreviewViewModel.cs`: from an `AiOutboundPreview`; `HeaderText` ("To {host}, model {model}"),
  `Parts` (`AiPreviewPartViewModel`: `Title`, `Text`, `IsIncluded` two-way, `RedactionText` "{0} values hidden"), `SystemText`,
  `UserText`, `HistoryCountText`, `SummaryText` ("{0} characters, about {1} tokens, {2} values hidden") updated live, `Result`
  (the preview with exclusions applied) for "Send"; "Cancel" returns null. Nothing is editable except the checkboxes.
- `src/Yaapic.ViewModels/Ai/ProposalReviewViewModel.cs`, constructor `(AiProposal proposal, IProposalTarget target)`;
  `IProposalTarget` (ViewModels) gives `HttpRequestDefinition? ActiveRequest`, `void ReplaceActiveDraft(HttpRequestDefinition)`,
  `void OpenAsNew(HttpRequestDefinition)`, `string? CurrentScript(ScriptPhase)`, `void SetScript(ScriptPhase, string)`, `FolderDefinition?
  TargetFolder`, `void SetFolderDescription(string)`, `IEnumerable<string> VariableNames`, `Task SetClipboardTextAsync(string)`
  (implemented over `TabsViewModel`, the active `RequestEditorViewModel` and the folder settings, in M9-80).
  - Request: `Fields` (`AiFieldChange` rows with `DiffItem` lines), `UnknownVariables` text, `Notes`, `OpenAsNewCommand`,
    `ApplyToActiveCommand` (enabled when `CanApplyTo`), each closing the dialog.
  - Script: `DiffLines` against the current script, `Warnings`, `ReplaceCommand`, `AppendCommand`.
  - Documentation: diff against the folder description when a folder is the target with `ApplyCommand`; always `CopyCommand`.
  - Every command changes only the editor draft or the folder draft (marked dirty); none saves, sends or runs.

## Out of scope

Views; entry points (M9-80).

## Acceptance criteria

- [x] Tests with fakes: unticking a part updates the summary and the result; cancel returns null; request proposal opens as new and
  applies to the active draft (id kept, tab dirty, nothing saved, the fake sender sees no send); WebSocket active request disables
  apply; script replace and append; documentation apply and copy; unknown variables listed.
- [x] Strings EN and FR; architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(viewmodels): add the AI preview and proposal review`
