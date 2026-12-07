# M9-103: ViewModel: run visual states of nodes and edges

Status: done
Platform: any
Depends on: M9-101

## Goal

While a flow runs, the canvas shows each node's and edge's state with colour and animation: the node running now, nodes that passed,
failed, errored or were skipped, nodes never reached, the edge being travelled, edges taken (and taken from a failure) and edges not
taken. This card puts every state decision and the motion flags in the canvas view model, testable without a UI; M9-105/M9-106
(WinUI) and M9-108/M9-109 (Avalonia) only draw them.

## Design decisions

- Read first: ADR 0031 "Editor" (run state on the canvas), ADR 0032 (progress, `FlowStepResult`), M9-18, M9-98;
  `src/Yaapic.ViewModels/Flows/FlowCanvasViewModel.cs` (`ResetRunState`, `MarkRunning`, `MarkStep`), `FlowNodeViewModel.cs`,
  `FlowEdgeViewModel.cs`, `FlowInput.cs` (`FlowNodeRunState`), `FlowsViewModel.Run.cs` (`RunAsync`, `OnProgress`, `ClearResults`),
  `src/Yaapic.Core/Flows/FlowStepOutcome.cs`, `FlowRunProgress.cs`, `FlowStepResult.cs`, `Core/Runner/RunStatus`.
- Existing data is kept: `FlowStepOutcome` → `FlowNodeRunState` mapping, `RunCount`/`RunCountText`, only depth-0 progress marks the
  canvas (a `flow` node stays `Running` while its sub-flow runs).
- **Node**: `FlowNodeRunState` gains `NotReached` (appended last). `FlowNodeViewModel.RunStateText` (empty for `None`): the Runner
  outcome strings already used by `FlowStepRowViewModel.OutcomeText` for passed/failed/error/skipped, plus new `flows.run.running`
  "Running" / "En cours" and `flows.run.notReached` "Not reached" / "Non atteint". Views expose it as the automation item status, so
  colour is never the only cue.
- **Edge**: new `FlowEdgeRunState { None, Active, Taken, Failed, NotTaken }` (in `FlowInput.cs` next to `FlowNodeRunState`).
  `FlowEdgeViewModel.RunState` (`[ObservableProperty]`) replaces the settable `IsTaken` field; `IsTaken` stays as a read-only computed
  property (`RunState is Active or Taken or Failed`, notified on `RunState` changes) so the current views keep working until M9-106/M9-109.
  `FlowEdgeViewModel.RunStateText` (empty for `None`): `Active` → `flows.run.running`; `Taken` → `flows.run.taken` "Taken" / "Emprunté";
  `Failed` → `flows.run.takenAfterFailure` "Taken after a failure" / "Emprunté après un échec"; `NotTaken` → `flows.run.notTaken`
  "Not taken" / "Non emprunté".
- **Run phase**: new `FlowRunPhase { Idle, Running, Finished }`, `FlowCanvasViewModel.RunPhase` (observable). `ResetRunState` → `Idle`
  (and every node `None`, every edge `None`); the first `MarkRunning` → `Running`; new `EndRun(RunStatus status)` → `Finished`.
  `Load` sets `Idle`.
- **Rules** (all in `FlowCanvasViewModel`):
  - `MarkStep(step)`: node state as today; every edge from `step.NodeId` on `step.Port` becomes `Failed` when the outcome is `Failed` or
    `Error`, else `Taken` (a later visit overwrites: the last taken state wins); those edges are remembered as the "last taken" set.
    Any `Active` edge returns to its taken state.
  - `MarkRunning(nodeId)`: edges of the last taken set whose `To == nodeId` become `Active` (their taken state is restored by the next
    `MarkStep` or `MarkRunning`); the node becomes `Running` as today.
  - `EndRun(status)`: `Active` edges return to their taken state; a node still `Running` becomes `Error` when `status` is
    `RunStatus.Failed`, else `Skipped` (canceled or stopped); nodes in `None` become `NotReached`; edges in `None` become `NotTaken`.
- **Motion**: `FlowCanvasViewModel.ReduceMotion` (`[ObservableProperty]`, set by the views from the operating system) and
  `IsRunAnimated => RunPhase == Running && !ReduceMotion` (notified on both). New static class `FlowRunMotion` (public consts used by both
  views so they match): `PulsePeriodMs = 1200` (running node glow), `DashPeriodMs = 800` (active edge dash march), `StateFadeMs = 150`
  (colour change), `NotReachedOpacity = 0.45`, `ActiveDash = [6, 4]`. With reduced motion the views draw the same colours with no
  pulse, no dash march and no fade.
- `FlowsViewModel.RunAsync` calls `Canvas.EndRun(result.Status)` after the run (also when it ends canceled or failed; `ClearResults`
  keeps calling `ResetRunState`).
- ADR 0031, "Run state on the canvas" bullet: rewrite it with the node states (including not reached), the edge states (active, taken,
  taken from a failure, not taken), the reduced-motion rule and "colour is never the only cue (badge glyph, automation status)".

## Out of scope

Drawing (M9-105 to M9-109); nested sub-flow nodes inside the called flow (the caller's `flow` node only); a user setting for motion
(the views read the operating system).

## Acceptance criteria

- [x] `tests/Yaapic.ViewModels.Tests/Flows/FlowCanvasViewModelTests.cs`: a scripted progress sequence (start → request passed on `out` →
  condition running → condition failed on `false` → end) gives the expected node and edge states after each call, including one
  `Active` edge at a time; a for-each loop re-running a node keeps the last taken state and counts; `EndRun(Completed)` marks unvisited
  nodes `NotReached` and untaken edges `NotTaken`; `EndRun(Canceled)` turns the running node `Skipped`, `EndRun(Failed)` turns it
  `Error`; `ResetRunState` and `Load` return to `Idle` with every state `None`.
- [x] `IsRunAnimated` is true only while running without `ReduceMotion`; property-change notifications for `RunPhase`, `IsRunAnimated`,
  `RunState`, `IsTaken` and `RunStateText` (node and edge) are raised; the texts in English and French.
- [x] `FlowsViewModelRunTests.cs`: after a run (fake step executor), the canvas is `Finished` and unvisited nodes are `NotReached`.
- [x] Localization tests green; architecture tests green; 0 warnings, XML docs, all tests green; ADR 0031 updated.

## Suggested commit message

`feat(flows): run visual states of canvas nodes and edges`
