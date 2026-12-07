# M9-13: Core: flow canvas geometry and hit testing

Status: done
Platform: any
Depends on: M9-04

## Goal

The pure geometry the canvas view model and both front-ends share: node sizes, port positions, edge curves, hit testing, snapping and
the viewport transform (ADR 0031, "Canvas geometry").

## Design decisions

- Read first: ADR 0031.
- `src/Yaapic.Core/Flows/Canvas/` (namespace `Yaapic.Core.Flows.Canvas`), no UI type (own small structs):
  - `FlowPoint(double X, double Y)` and `FlowRect(double X, double Y, double Width, double Height)` (`readonly record struct`, with
    `Contains`, `Union`, `Inflate`).
  - `FlowBezier(FlowPoint P0, FlowPoint P1, FlowPoint P2, FlowPoint P3)` with `FlowPoint At(double t)` and
    `double DistanceTo(FlowPoint p, int segments = 24)` (minimum distance to the polyline of `segments` pieces).
  - `FlowGeometry` (static): constants `NodeWidth = 200`, `HeaderHeight = 40`, `PortRowHeight = 24`, `InputPortY = 20`, `Grid = 20`,
    `PortRadius = 8`, `EdgeTolerance = 6`, `MinZoom = 0.25`, `MaxZoom = 2.0`, `WheelFactor = 1.1`, `FitMargin = 40`;
    `double NodeHeight(FlowNodeKind kind)`; `FlowRect Bounds(FlowNode node)`; `FlowPoint InputPort(FlowNode node)`;
    `FlowPoint OutputPort(FlowNode node, string port)` (row of the port in `FlowPorts.OutputsOf`; unknown port -> `ArgumentException`);
    `FlowBezier Edge(FlowPoint from, FlowPoint to)` (control rule of the ADR); `FlowPoint Snap(FlowPoint p)` (round to the grid);
    `FlowRect? ContentBounds(IReadOnlyList<FlowNode> nodes)` (null when empty).
  - `FlowHit` discriminated by `FlowHitKind` (`None`, `Node`, `OutputPort`, `InputPort`, `Edge`): `FlowHit(FlowHitKind Kind, Guid? NodeId,
    string? Port, Guid? EdgeId)`.
  - `FlowHitTester` (static): `FlowHit HitTest(FlowDefinition flow, FlowPoint canvasPoint, double zoom)`; tolerances are
    `PortRadius / zoom` and `EdgeTolerance / zoom`; priority: output port, input port, node (last in the list wins), edge (closest within
    tolerance), none.
  - `FlowViewport(double Zoom, double OffsetX, double OffsetY)` (`readonly record struct`): `static Default` (1, 0, 0);
    `FlowPoint ToCanvas(FlowPoint screen)`, `FlowPoint ToScreen(FlowPoint canvas)`; `FlowViewport ZoomAt(FlowPoint screen, double factor)`
    (clamped to the range, the canvas point under `screen` stays under it); `FlowViewport PanBy(double dx, double dy)`;
    `static FlowViewport Fit(FlowRect content, double viewportWidth, double viewportHeight)` (content inflated by `FitMargin`, zoom =
    min of the two ratios, at most 1, at least `MinZoom`, centred); `FlowViewport ResetZoom(double viewportWidth, double viewportHeight)`
    (zoom 1 about the viewport centre).

## Out of scope

Interaction state (M9-15), rendering.

## Acceptance criteria

- [x] Tests in `Yaapic.Core.Tests/Flows/Canvas/`: node heights per kind; port positions for a condition at (100, 60); edge control
  points for a forward and a backward edge (`d` minimum 40); `Bezier.At(0/1)` and a distance; snapping of (29, 31) and (-11, 9); hit test
  priority (a port over its node, a node over an edge, the topmost of two overlapping nodes), edge hit within and outside tolerance at
  zoom 0.5 and 2; `ZoomAt` keeps the point under the pointer and clamps; `Fit` for a wide and a tall content and an empty flow is not
  called (null bounds); round trip `ToCanvas(ToScreen(p))`.
- [x] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(core): add the flow canvas geometry`
