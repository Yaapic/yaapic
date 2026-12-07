# M9-18: ViewModel: flow run and results

Status: done
Platform: any
Depends on: M9-11, M9-12, M9-17

## Goal

Run the selected flow from the Flows view, show the progress on the canvas and the steps in the results panel, and export a report
(ADR 0032, "Results", "Reports").

## Design decisions

- Read first: ADR 0032; `src/Yaapic.ViewModels/Runner/RunnerViewModel.cs` (run/stop, progress on the UI thread, console lines, results
  rows and filter, export through `SaveFileAsync`, `IsRunning`), `RunnerResultRowViewModel.cs`, `VariableScopeRunSource.cs`; M9-15
  (`MarkRunning`, `MarkStep`, `IsReadOnly`).
- `FlowsViewModel` (new partial file `FlowsViewModel.Run.cs`) gains `FlowRunner` (and what it needs, built the way the Runner's executor
  is) through its constructor:
  - `RunCommand` (`CanExecute`: a flow is selected, not running, `Issues.HasErrors` false): run the **current** definition, saved or not
    (unsaved edits are run, not saved). `KeepVariableValues` (default true) -> `FlowRunOptions.PersistVariables`.
    `StopCommand` cancels. `IsRunning`; while running, `Canvas.IsReadOnly` is true, selecting another flow, New, Duplicate and Delete
    are disabled.
  - Progress: `Canvas.ResetRunState()` at start; `MarkRunning`/`MarkStep` from `FlowRunProgress`; each step's console lines go to the
    console panel as the Runner does; a row is appended to `Steps`.
  - `Steps` (`FlowStepRowViewModel`: `Index` (1-based text), `NodeName`, `KindText`, `Outcome`, `OutcomeText`, `PortText`, `DurationText`,
    `StatusText` (request status or empty), `Tests`, `Console`, `Error`), `Filter` (`All`, `Failed`: outcome `Failed` or `Error`),
    `SelectedStep` (selecting it calls `Canvas.Select(nodeId)`), `SummaryText` ("{steps} steps · {requests} requests · {passed} tests
    passed · {failed} failed · {duration}"), `StatusText` of the run (completed, canceled, failed with the error), `HasResult`.
  - `ExportJsonCommand`, `ExportJUnitCommand`: `FlowReportJson`/`FlowReportJUnit` through `IDialogService.SaveFileAsync` with the
    suggested name; enabled when a result exists and no run is going.
  - The result belongs to the flow that ran; selecting another flow clears the panel (results are not kept per flow).
  - `IsRunning` is exposed for the shell's close prompt (M9-19).
- Strings (EN and FR): `flows.run` "Run"/"Exécuter", `flows.stop` "Stop"/"Arrêter", `flows.keepValues` "Keep variable
  values"/"Conserver les valeurs des variables", `flows.results` "Results"/"Résultats", `flows.filter.all` "All"/"Tout",
  `flows.filter.failed` "Failed"/"Échecs", `flows.summary` (the summary pattern above), `flows.status.completed` "Completed"/"Terminé",
  `flows.status.canceled` "Stopped"/"Arrêté", `flows.status.failed` "Failed: {0}"/"Échec : {0}", `flows.exportJson` "Export
  JSON"/"Exporter en JSON", `flows.exportJUnit` "Export JUnit"/"Exporter en JUnit", outcome texts reuse the Runner's strings.

## Out of scope

The shell and composition (M9-19), views.

## Acceptance criteria

- [x] Tests in `Yaapic.ViewModels.Tests/Flows/` with fake senders (as the M6-21 tests): run produces rows in order and marks nodes and
  taken edges; `RunCommand` disabled with a validation error; running an unsaved edit does not save; Stop cancels (held-open fake send)
  and the status says stopped; read-only canvas during the run; the Failed filter; selecting a row selects the node; both exports go
  through `SaveFileAsync` with the suggested names and parse; `KeepVariableValues` off does not persist an environment change; selecting
  another flow clears the results.
- [x] Localization tests green; architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(viewmodels): run flows and show their results`
