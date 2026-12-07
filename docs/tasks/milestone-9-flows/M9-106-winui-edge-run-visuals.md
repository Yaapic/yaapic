# M9-106: WinUI: edge run visuals

Status: todo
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

- [ ] AOT publish of `Yaapic.App.WinUI`: 0 IL2xxx/IL3xxx warnings; the exe starts.
- [ ] Manual check on the published exe with the `flows` seed (each item PASS / not run in Notes): during a run the edge into the
  running node marches toward it; after the run, edges are green (taken), red (taken after a failed or error step, if the seed run has one; else checked on a flow made for it) or faded
  (not taken); reduced motion keeps still dashes; dark and light; the timer stops after the run (no CPU use at idle, checked in Task
  Manager).
- [ ] 0 warnings, all tests green.

## Suggested commit message

`feat(winui): show edge run states on the flow canvas`
