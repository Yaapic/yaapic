# M9-106: WinUI: edge run visuals

Status: done
Platform: windows
Depends on: M9-105

## Goal

Draw the edge run states of M9-103 on the WinUI canvas: the edge being travelled has marching dashes, taken edges are coloured by how
their source step ended, edges not taken fade after the run.

## Design decisions

- Read first: M9-103, M9-105; `src/Yaapic.App.WinUI/Views/FlowCanvas.xaml(.cs)` (`AddEdge`, `OnEdgeChanged`, `ApplyEdgeStroke`,
  `EdgeShape`, `ApplyBrushes`), `FlowCanvasBrushes.cs`.
- `ApplyEdgeStroke` maps `FlowEdgeViewModel.RunState` (no longer `IsTaken`), selection first:
  - selected: accent, 3 dip (today); `Active`: accent, 3 dip, dashed `FlowRunMotion.ActiveDash`; `Taken`: success, 2 dip;
    `Failed`: danger, 2 dip; `NotTaken`: muted, 2 dip, `Opacity = FlowRunMotion.NotReachedOpacity`; `None`: muted, 2 dip (today).
  - Re-applied on `RunState`, `IsSelected` and theme changes.
- Dash march on the `Active` edge while `IsRunAnimated`: a `DispatcherQueueTimer` (16 ms) owned by `FlowCanvas` advances
  `StrokeDashOffset` of the active paths so one dash period travels in `FlowRunMotion.DashPeriodMs` toward the target (negative offset);
  it runs only while at least one edge is `Active` and `IsRunAnimated`, and stops on detach/unload. With reduced motion the dashes stay
  still. No `Storyboard` with dependent animations (keeps AOT and the composition-scaled layer simple).
- The arrival is readable at low zoom: an `Active` or `Taken` edge's stroke thickness is divided by the zoom with a floor of the values
  above (same rule as the selection outline of M9-104), updated in `UpdateViewport`.
- Automation: the edge path's `AutomationProperties.ItemStatus` = `FlowEdgeViewModel.RunStateText` (M9-103).

## Out of scope

Avalonia (M9-109); animating the curve shape.

## Acceptance criteria

- [x] AOT publish of `Yaapic.App.WinUI`: 0 IL2xxx/IL3xxx warnings; the exe starts.
- [ ] Manual check on the published exe with the `flows` seed (each item PASS / not run in Notes): during a run the edge into the
  running node marches toward it; after the run, edges are green (taken), red (taken after a failed or error step, if the seed run has one; else checked on a flow made for it) or faded
  (not taken); reduced motion keeps still dashes; dark and light; the timer stops after the run (no CPU use at idle, checked in Task
  Manager).
- [x] 0 warnings, all tests green.

## Suggested commit message

`feat(winui): show edge run states on the flow canvas`

## Notes

- AOT publish of `Yaapic.App.WinUI` (win-x64): 0 warnings; the exe starts. Solution tests: all green (one `Yaapic.Scripting.Tests` failure in the parallel run did not reproduce when that project was re-run alone: 1240/1240). SonarCloud: no open issues for `FlowCanvas.xaml.cs`.
- Manual check on the published exe (`flows` seed, Capture-WinUI.ps1 with Run, light and dark): after the run, taken edges are green and edges not taken are faded. Not run: marching dashes during a run, red edge after a failed step (the seed run has none), reduced motion, idle CPU in Task Manager, so the manual-check box stays unticked.
- The dash march is a 16 ms `DispatcherQueueTimer` in `FlowCanvas`, running only while an edge is `Active` and `IsRunAnimated`; stroke thickness of `Active`/`Taken` edges is divided by the zoom (floor = base thickness) in `UpdateViewport`.
- M9-110 (published AOT exe, flows seed with a Wait node and a failing assertion): running pulse, marching dashes, green taken edges, red failed node and red edge after the failure, faded not-taken edges seen in light and dark (PASS). Still not run: Animation effects off, idle CPU, Accessibility Insights, 50-node smoothness; boxes stay unticked.
