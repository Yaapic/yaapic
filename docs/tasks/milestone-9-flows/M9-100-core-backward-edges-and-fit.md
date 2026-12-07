# M9-100: Core: backward edge routing and edge-aware Fit

Status: todo
Platform: any
Depends on: M9-27

## Goal

Fix defect 1 of M9-26 (`docs/screenshots/m9/README.md`): a connection whose target lies left of its source ("Each user" done to
"Log in" in the `flows` seed) swings far out, crosses the canvas and can leave the visible area although Fit shows every node.

## Design decisions

- Read first: ADR 0031 "Canvas geometry"; `src/Yaapic.Core/Flows/Canvas/FlowGeometry.cs` (`Edge`, `ContentBounds`),
  `FlowBezier.cs`, `FlowHitTester.cs` (samples `FlowGeometry.Edge`, so hit testing follows the new curve with no change),
  `src/Yaapic.ViewModels/Flows/FlowCanvasViewModel.cs` (`Fit`, `SetViewportSize`, `IsVisible`).
- Cause: `d = max(40, |p3.x − p0.x| / 2)`; for an edge going 800 to the left, both control points sit 400 beyond their ends, so the
  curve bulges 300 past the source on the right and past the target on the left.
- **Backward edges** (`to.X < from.X + 2 × 40`, the input port is left of or close to the output port): `d = clamp(|p3.y − p0.y| / 4,
  40, 100)` (new private constant `MaxBackwardControlDistance = 100`). The curve then leaves the source to the right, loops back and
  enters the target from the left within 100 dip of each end. Forward edges keep today's formula (no visual change).
- **Edge-aware bounds**: new `FlowGeometry.ContentBounds(FlowDefinition flow)` returns the union of the node bounds and, for every
  drawable edge (both nodes exist, port belongs to the source kind, as `FlowCanvasViewModel.SyncEdges` filters), the bounding box of
  its four Bézier points (the convex hull contains the curve). Keep the `IReadOnlyList<FlowNode>` overload (used by tests) unchanged;
  existing `FlowCanvasViewModelTests` that compute the expected Fit from the node bounds switch to the new overload where the flow has
  edges.
- `FlowCanvasViewModel.Fit` and the "was every node visible" test in `SetViewportSize` use the new overload, so Fit shows the edges too.
- ADR 0031 "Canvas geometry": update the edge bullet (forward and backward `d`) and the "Fit" sentence ("the node and edge bounds plus
  a 40 margin").

## Out of scope

Orthogonal or obstacle-avoiding routing; moving nodes of the seed (the screenshot seed stays as is so M9-110 shows the fix).

## Acceptance criteria

- [ ] `tests/Yaapic.Core.Tests/Flows/Canvas/FlowGeometryTests.cs`: forward edges unchanged (existing tests green); a backward edge with
  `dx = −800, dy = 0` has control points within 40 of its ends horizontally; `dy = 600` gives `d = 100`; `ContentBounds(flow)` includes
  the control-point box of a backward edge and ignores an edge from a missing node.
- [ ] `FlowHitTesterTests`: a point on the new backward curve hits the edge; a point where the old bulge was does not.
- [ ] `FlowCanvasViewModelTests`: after `Fit` on a flow with a backward edge, every edge control point is inside the viewport.
- [ ] ADR 0031 updated; 0 warnings, XML docs on new public members, all tests green.

## Suggested commit message

`fix(flows): route backward edges near their nodes and fit the edges`
