# M9-98: ViewModel: sub-flow wiring, "Open flow" and nested results

Status: done
Platform: any
Depends on: M9-94, M9-95, M9-97

## Goal

Connect sub-flows in `FlowsViewModel` (M9-17, M9-18): give the canvas, inspector, issues and runner the workspace flows, open a called
flow, warn before deleting a called flow, and show nested steps in the results panel (ADR 0037, "Execution" resolution, "Editor").

## Design decisions

- Read first: ADR 0037; M9-17, M9-18; `src/Yaapic.ViewModels/Flows/FlowsViewModel.cs` (`_definitions`, `Show`, `StoreAndSelectAsync`,
  `DeleteAsync`), `FlowsViewModel.Run.cs`, `FlowStepRowViewModel.cs`, `FlowRows.cs`.
- Flows given to the canvas and issues (`SetFlows`): the saved definitions (`_definitions.Values`), refreshed after load, refresh, save,
  new, duplicate and delete.
- "Open flow": the inspector's `OpenFlowRequested` -> `SelectAsync` of that list item (the unsaved-edits prompt applies; Cancel keeps
  the current flow); disabled while running.
- Delete: when other saved flows have a `flow` node calling the selected flow, the confirmation text is `flows.deleteUsedText`
  "'{0}' is used by {1} other flows; their sub-flow nodes will show 'Missing flow'." / "« {0} » est utilisé par {1} autres flux ; leurs
  nœuds de sous-flux afficheront « Flux introuvable »." instead of `flows.deleteText`. Duplicate keeps `FlowId` values (no change).
- Run: `FlowRunOptions.Flows = new ListFlowResolver(_definitions.Values)` (called flows run as saved; the root runs its current
  definition, as today). `RunCommand` stays disabled while `Issues.HasErrors` (now including cross-flow errors).
- Progress: `MarkRunning`/`MarkStep` only for depth 0 (the `flow` node stays running while its child runs).
- Results rows: `FlowStepRowViewModel` gains `Depth`, `Indent` (16 dip per depth, as a number the views bind), `ParentIndex`,
  `CalledFlowText` (shown after the kind for `flow` steps), `HasChildren`, `IsExpanded` (default true; `ToggleCommand`), `IsVisible`
  (false when an ancestor is collapsed). Rows are kept in step-index order: a `flow` row is inserted above its nested rows when it ends.
  The Failed filter keeps failed nested rows with their indent. Selecting a nested row selects its top-level ancestor's node on the
  canvas.

## Out of scope

Views (M9-99, M9-23).

## Acceptance criteria

- [x] Tests in `Yaapic.ViewModels.Tests/Flows/` with `InMemoryFlowStore`, `FakeDialogService` and fake senders: the canvas summary of a
  `flow` node follows a rename of the called flow after save; "Open flow" selects the called flow, prompts with unsaved edits, and
  Cancel keeps the selection; deleting a called flow shows the "used by" text with the count; a run of a root calling a child gives rows
  in index order with the child rows indented under the `flow` row, collapse hides them, selecting one selects the `flow` node; only
  top-level nodes get badges; a cross-flow error disables Run.
- [x] Localization tests green; architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(viewmodels): wire sub-flows and show nested results`
