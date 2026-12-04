# M9-17: ViewModel: flows list, editing and saving

Status: todo
Platform: any
Depends on: M9-06, M9-16

## Goal

`FlowsViewModel`, the view model of the Flows section: the list of flows, create, duplicate, delete, select with an unsaved-changes
prompt, save, and the canvas, inspector and issues of the selected flow (ADR 0031, "Main window section").

## Design decisions

- Read first: ADR 0031; `src/Yaapic.ViewModels/Mocks/MockServersViewModel.cs` (list, `IsDirty`, `ConfirmLeaveAsync`,
  `ConfirmUnsavedAsync`, delete confirmation, save errors), `src/Yaapic.ViewModels/Monitors/MonitorsViewModel.cs` (loading from a store),
  `src/Yaapic.ViewModels/Runner/RunnerSetupViewModel.cs` (how the request tree reaches an automation view model and follows workspace
  changes); M9-15, M9-16.
- `src/Yaapic.ViewModels/Flows/FlowsViewModel.cs` (constructor: `IFlowStore`, `IDialogService`, the request tree source the Runner uses,
  the console sink the Runner uses, and the run collaborators added by M9-18):
  - `ObservableCollection<FlowListItemViewModel> Flows` (`Id`, `Name`, `IsDirty`), `SelectedFlow`, `Canvas`, `Inspector`, `Issues`,
    `IsDirty` (`!Canvas.Definition.IsEquivalentTo(saved)`), `HasFlow`.
  - `Task EnsureLoadedAsync()` (first time the section is shown; listing warnings go to the console panel as warnings) and
    `RefreshCommand`.
  - `NewFlowCommand`: `FlowDefinition.Create(unique name "New flow", "New flow 2", ...)`, saved at once, selected.
    `DuplicateCommand`: copy with new ids for the flow, nodes and edges (edges remapped), name "{name} copy", saved, selected.
    `DeleteCommand`: `ConfirmAsync` (`flows.deleteTitle`, `flows.deleteText`), then `DeleteAsync`; selects the next flow.
  - Selecting another flow (`SelectAsync`) and leaving with edits call `ConfirmLeaveAsync` (Save / Discard / Cancel, as mocks); Cancel
    keeps the current selection.
  - `SaveCommand` (`CanExecute` = `IsDirty`): `SaveAsync(Canvas.Definition)`; a `StorageException` shows `flows.saveFailed` through the
    dialog service and keeps `IsDirty`; the list item name follows the saved name; list re-sorted.
  - The request resolver given to the canvas and the inspector is rebuilt (`TreeFlowRequestResolver`) when the request tree changes.
  - `OpenRequestRequested` of the inspector is forwarded as `FlowsViewModel.OpenRequestRequested` for the shell (M9-19).
- Strings (EN and FR): `flows.title` "Flows"/"Flux", `flows.new` "New flow"/"Nouveau flux", `flows.duplicate` "Duplicate"/"Dupliquer",
  `flows.delete` "Delete"/"Supprimer", `flows.save` "Save"/"Enregistrer", `flows.deleteTitle` "Delete flow?"/"Supprimer le flux ?",
  `flows.deleteText` "'{0}' will be deleted from the workspace."/"« {0} » sera supprimé de l'espace de travail.", `flows.saveFailed`
  "The flow could not be saved: {0}"/"Le flux n'a pas pu être enregistré : {0}", `flows.empty` "No flow yet. Create one to chain
  requests visually."/"Aucun flux. Créez-en un pour enchaîner des requêtes visuellement.", `flows.copySuffix` "copy"/"copie".

## Out of scope

Running (M9-18), the shell and composition (M9-19), views.

## Acceptance criteria

- [ ] Tests in `Yaapic.ViewModels.Tests/Flows/FlowsViewModelTests.cs` with `InMemoryFlowStore` and `FakeDialogService`: load and sort;
  new (unique names, saved, selected, one start node); duplicate (new ids, edges remapped); delete with confirm yes and no; edit makes
  `IsDirty`, save clears it and renames the list item; switching with edits asks and each answer (Save, Discard, Cancel) behaves; a save
  failure keeps `IsDirty` and shows the message; a request tree change refreshes node summaries.
- [ ] Localization tests green; architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(viewmodels): list, edit and save flows`
