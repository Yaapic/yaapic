# M9-109: Avalonia: edge run visuals

Status: done
Platform: unix
Depends on: M9-106, M9-108

## Goal

The Avalonia counterpart of M9-106: edge run states of M9-103 drawn by `FlowEdgeLayer`, with the marching dashes on the active edge.

## Design decisions

- Read first: M9-103, M9-106 (stroke table, Notes), M9-22 (batching: one `DrawGeometry` per edge is too slow with 400 edges);
  `src/Yaapic.App.Avalonia/Controls/FlowEdgeLayer.cs` (`Render`, `IsStyled`, `Build`, `OnEdgeChanged`).
- `IsStyled` becomes `IsSelected || RunState != None`; the batched static and moving geometries keep only `None` edges. Styled edges are
  grouped by stroke (one `StreamGeometry` per distinct pen: taken, failed, not taken, active, selected), so a finished 400-edge run draws
  at most five extra geometries. Pens follow the M9-106 table; `NotTaken` uses the muted brush with `FlowRunMotion.NotReachedOpacity`
  pushed with `context.PushOpacity`. Re-render on `RunState` changes (replace the `IsTaken` case in `OnEdgeChanged`) and on
  `IsRunAnimated` changes of the canvas view model.
- Dash march while an edge is `Active` and `IsRunAnimated`: `TopLevel.RequestAnimationFrame` loop that sets the dash offset from the
  elapsed time (`FlowRunMotion.DashPeriodMs` per period, toward the target) and invalidates only this layer; the loop stops when no
  edge is active, on detach or when motion is reduced (still dashes).
- Stroke thickness of active and taken edges divided by the zoom with the M9-106 floors.

## Out of scope

Animating the curve shape.

## Acceptance criteria

- [x] AOT publish of `Yaapic.App.Avalonia` for the host RID: 0 IL2xxx/IL3xxx warnings; the exe starts and exits cleanly.
- [ ] Runtime check on macOS or Linux (the M9-106 manual list); if not possible, say so in Notes and tick only the build and AOT items.
- [x] 0 warnings, all tests green.

## Suggested commit message

`feat(avalonia): show edge run states on the flow canvas`

## Notes

- AOT publish of `Yaapic.App.Avalonia` (win-x64): 0 warnings; the exe starts and stays up (stopped afterwards). Solution tests: all green (a flaky failure in one parallel run did not reproduce on re-run). SonarCloud: no open issues for `FlowEdgeLayer.cs`.
- Styled edges are grouped by (run state, selection), one `StreamGeometry` and pen per group. The dash march is a `TopLevel.RequestAnimationFrame` loop that runs only while an edge is `Active` and `IsRunAnimated`, stops on detach, and the offset comes from a `Stopwatch`.
- Not run: the runtime check on macOS/Linux (and visual check on Windows), so that box stays unticked.
