# M9-22: Avalonia: flow canvas control

Status: todo
Platform: unix
Depends on: M9-03, M9-15, M9-20

## Goal

The Avalonia `FlowCanvas`, matching the WinUI control of M9-20: draws a `FlowCanvasViewModel` and forwards pointer and key events.

## Design decisions

- Read first: M9-20 (layers, styles, badges, events), `docs/spikes/m9-flows.md` (Avalonia technique), M9-15;
  `src/Yaapic.App.Avalonia/Controls/LineChart.cs` (`Render` override, `AffectsRender`, brushes from resources).
- `src/Yaapic.App.Avalonia/Controls/FlowEdgeLayer.cs` (`Control`): `Render` draws the dotted grid for the visible area, every edge as a
  cubic Bézier (`StreamGeometry`, same strokes as WinUI) and the dashed pending edge, applying the view model's zoom and offset itself;
  re-renders on viewport, `Edges` collection, `Curve`, `IsTaken`, `IsSelected` and `PendingEdge` changes (subscriptions released when the
  view model changes).
- `src/Yaapic.App.Avalonia/Views/FlowCanvas.axaml(.cs)` (`UserControl`, `ViewModel` styled property): a clipped `Panel` with the
  `FlowEdgeLayer` below an `ItemsControl` of nodes on a `Canvas` panel whose `RenderTransform` is a `MatrixTransform` (scale and translate
  from the view model, `RenderTransformOrigin` top-left). Node template as M9-20 (compiled bindings; `Canvas.Left`/`Canvas.Top`
  bound in the item container theme, which Avalonia supports). Pointer events with capture, `PointerWheelChanged` (`Delta.Y × 120`),
  `KeyDown` mapping, `Bounds` changes -> `SetViewportSize`; focusable with a focus adorner. Code-behind forwards events only.

## Out of scope

The Flows view (M9-23).

## Acceptance criteria

- [ ] AOT publish of `Yaapic.App.Avalonia` for the host RID: 0 IL2xxx/IL3xxx warnings; the exe starts and exits cleanly.
- [ ] Runtime check on macOS or Linux (the M9-20 list); if not possible, say so in Notes and tick only the build and AOT items.
- [ ] 0 warnings, all tests green.

## Suggested commit message

`feat(avalonia): add the flow canvas`
