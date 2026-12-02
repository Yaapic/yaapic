# M6-94: ViewModel: unsaved state of mock servers and routes

Status: todo
Platform: any
Depends on: M6-89

## Goal

Expose which mock server and which routes have unsaved edits, enable Revert only when there is something to revert, and ask about
unsaved mock edits when Yaapic closes, so the WinUI and Avalonia views (M6-95, M6-96) only bind.

Found while testing the AOT build (2026-12-02): a 403 fallback route was added without pressing Save, the running server kept
answering 404, and nothing on screen said the edit was not applied.

## Design decisions

- Read first: `src/Yaapic.ViewModels/Mocks/MockServersViewModel.cs` (`IsDirty`, `Touch`, `BuildDefinition`, `LoadEditor`,
  `SaveEditedAsync`, `SelectServerAsync`, `RefreshServers`), `MockRouteViewModel.cs` (`OnPropertyChanged` exclusion list, `Touch`),
  `MockServerItemViewModel.cs`, `MockRoute.IsEquivalentTo` and `MockServerDefinition.IsEquivalentTo` in `src/Yaapic.Domain/Mocks/`,
  `src/Yaapic.ViewModels/Shell/ShellViewModel.cs` (`RequestCloseAsync`) and `ShellViewModel.Automation.cs` (`Section`, `Mocks`).
- What already exists and is kept: `MockServersViewModel.IsDirty` (computed with `IsEquivalentTo` against the saved definition),
  `SaveCommand` enabled only when dirty, `RevertCommand`, and the Save / Discard / Cancel prompt of `SelectServerAsync` when another
  server is selected. No new dirty mechanism: everything below derives from the existing `_saved` definition and `IsEquivalentTo`.
- `RevertCommand`: `CanExecute = nameof(CanSave)` (the existing `IsDirty` check); add `[NotifyCanExecuteChangedFor(nameof(RevertCommand))]`
  on `_isDirty` next to the Save one.
- `MockServerItemViewModel`: new observable `bool IsDirty` (XML doc: "unsaved edits in the editor"). `MockServersViewModel` keeps the
  selected item in sync: in `partial void OnIsDirtyChanged(bool value)` set `_selectedServer.IsDirty = value` when there is a selected
  item; when the selection changes (`SelectServerAsync`) or the list is rebuilt (`RefreshServers`), the previous item gets `false`
  (its edits were saved or discarded) and the new one the current `IsDirty`.
- `MockRouteViewModel`: new observable `bool IsModified` (XML doc: "the route is new or differs from its saved version"). Add
  `nameof(IsModified)` to the exclusion list of `OnPropertyChanged` (like `IssueText`), otherwise setting it calls `Touch` and loops.
- `MockServersViewModel.Touch()`, when not loading: after computing `IsDirty`, set for each route
  `route.IsModified = _saved?.Routes.FirstOrDefault(r => r.Id == route.Id) is not { } saved || !route.ToRoute().IsEquivalentTo(saved)`
  (a new or duplicated route has no saved twin, so it is modified). Reordering or deleting routes marks the server dirty only, no route.
  `LoadEditor` and a successful `SaveEditedAsync` reset every `IsModified` to `false` (a failed save keeps them).
- Unsaved prompt reuse: extract the Save / Discard / Cancel `switch` of `SelectServerAsync` into a public
  `Task<bool> ConfirmLeaveAsync()` ("asks about unsaved edits of the selected server; `true` when the caller may go on": returns `true`
  at once when not dirty or no server is selected, `false` on Cancel or a failed save). `SelectServerAsync` calls it; behaviour unchanged.
- Close: `ShellViewModel.RequestCloseAsync`, after the tabs loop and before `QueueSave()`: when `Mocks is { IsDirty: true }`, set
  `Section = ShellSection.MockServers` (so the prompt is about what the user sees) and `return false` unless
  `await Mocks.ConfirmLeaveAsync()`. Today unsaved mock edits are lost silently on close.
- Decision, leaving the view: switching to another rail section does **not** prompt. The view model lives for the whole session
  (ADR 0023: the tools keep running while hidden), so the edits are still there when the user comes back, and the dirty indicators of
  M6-95/M6-96 show them. Selecting another server already prompts (kept); closing Yaapic prompts (new above).
- Strings: none new. The views reuse `Strings.CommonUnsavedChanges` ("Unsaved changes" / "Modifications non enregistrées"), as the
  request editor and the environments dialog already do.

## Out of scope

Views (M6-95, M6-96), docs (M6-93). The Monitors view has the same Save model and close gap; it is not changed here.

## Acceptance criteria

- [ ] Tests in `tests/Yaapic.ViewModels.Tests/Mocks/MockServersViewModelTests.cs` (`InMemoryMockServerStore`, the existing fake dialog
  service): `RevertCommand.CanExecute` false after load, true after an edit, false after Save and after Revert; editing the server name
  sets the selected item's `IsDirty`, Save and Revert clear it, and selecting another server (Discard) clears the previous item; editing
  one route's status sets only that route's `IsModified`, and editing it back to the saved value clears it; an added and a duplicated
  route are `IsModified`; moving a route sets `IsDirty` but no `IsModified`; a failed save (invalid path) keeps `IsDirty` and
  `IsModified`; `ConfirmLeaveAsync` returns true without a prompt when clean, and follows Save / Discard / Cancel when dirty.
- [ ] Test in `tests/Yaapic.ViewModels.Tests/AutomationShellTests.cs` (or `ShellViewModelTests.cs`, where the automation tools are
  attached): `RequestCloseAsync` with a dirty mock server asks once, switches `Section` to `MockServers`, returns false on Cancel, saves
  the server on Save (store updated) and returns true; no prompt when the mock server is clean.
- [ ] Architecture tests green, 0 warnings, XML docs on the new public members, all tests green.

## Suggested commit message

`feat(viewmodels): track unsaved mock server and route edits`
