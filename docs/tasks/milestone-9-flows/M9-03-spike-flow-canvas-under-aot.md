# M9-03: Spike: flow canvas on WinUI and Avalonia under Native AOT

Status: done
Platform: any
Depends on: M9-01

## Goal

Check that the canvas approach of ADR 0031 (built-in panels and shapes, logic in a view model, toolkit code that only renders and
forwards pointer events) is smooth and AOT-clean on both toolkits, and record the numbers and the positioning technique the canvas cards
(M9-20, M9-22) rely on.

## Design decisions

- Read first: ADR 0031 ("Canvas geometry", "Editor interaction", "Native AOT risks"), `docs/spikes/m6-load/` and M7-02 (layout and AOT
  settings of a throwaway spike program), `src/Yaapic.App.WinUI/Views/LineChart.cs` and `src/Yaapic.App.Avalonia/Controls/LineChart.cs`
  (how both front-ends draw today).
- Two throwaway programs under `docs/spikes/m9-flows/` (not in `Yaapic.sln`), `PublishAot=true`: `WinUiCanvas` (windows) and
  `AvaloniaCanvas` (run on Windows too, Avalonia is cross-platform). Each shows 300 nodes (200 × 64 rounded rectangles with two text
  lines and three port dots) and 400 Bézier edges on a dotted 20 grid, generated from a fixed seed, with a hand-written minimal view model
  (`INotifyPropertyChanged`, `X`/`Y` per node, zoom and offset).
- What each program must do: pan by dragging the background, zoom with the wheel about the pointer (0.25 to 2), drag a node (its edges
  follow), and log the frame time over a 5-second scripted pan and zoom (a `DispatcherTimer` moving the offset).
- **WinUI** variants to compare: (a) `ItemsControl` with a `Canvas` panel, positions set from code-behind with `Canvas.SetLeft/SetTop`
  on `PropertyChanged`; (b) `ItemsRepeater` with a custom `VirtualizingLayout` that arranges by `X`/`Y`. Edges: one `Path` per edge
  with a `PathGeometry`/`BezierSegment` updated in place. Transform: a `CompositeTransform` on the content root.
- **Avalonia** variants: (a) `ItemsControl` with a `Canvas` panel and compiled bindings of `Canvas.Left`/`Canvas.Top` in the item
  container theme; edges and grid drawn by one `Control` with a `Render` override (`StreamGeometry`). Transform: `MatrixTransform` on
  the content root.
- Record per toolkit and variant: IL2xxx/IL3xxx warnings of the AOT publish (must be 0), whether the AOT exe ran every step, the median
  and 95th-percentile frame time during the scripted pan/zoom and while dragging a node with 20 attached edges, and any trimming root
  or `DynamicDependency` needed (must be none).
- **Decisions to record** (later cards depend on them): (1) the WinUI node host (plan: variant (a)); (2) the Avalonia node host (plan:
  variant (a)); (3) whether edges on WinUI stay as `Path` elements (plan: yes; fallback: one `Path` per edge redrawn only on change, or
  a composition `ShapeVisual`, which would change M9-20).
- Output: `docs/spikes/m9-flows.md` with the results table, the machine and OS, and decisions (1) to (3). **If a decision differs
  from the plan**, say so at the end of this card: the parent session then updates M9-20 or M9-22 before they start.

## Out of scope

Yaapic production code; the Core geometry (M9-13) and the view model (M9-15).

## Acceptance criteria

- [x] The spike programs and `docs/spikes/m9-flows.md` committed; the document gives the warnings, frame times, run results and the
  three decisions.
- [x] `Yaapic.sln` unchanged, build still 0 warnings; no process left running.

## Suggested commit message

`docs(spike): check the flow canvas on WinUI and Avalonia under Native AOT`

## Notes

Results in [`docs/spikes/m9-flows.md`](../../spikes/m9-flows.md). Decisions (1) to (3) follow the plan (WinUI variant (a), Avalonia
variant (a), WinUI edges as `Path` elements). Two techniques differ from the plan and were updated in M9-20, M9-22 and ADR 0031
("Native AOT risks"):

- WinUI: the viewport is a composition `TransformMatrix` on the content visual, not a `CompositeTransform` (4 fps while zooming
  with the XAML transform, 60 fps with the composition matrix; text slightly soft above zoom 1).
- Avalonia: edges batched in one geometry for the static edges plus one for the edges of moving nodes, not one `DrawGeometry` per
  edge (10 fps with 400 separate draws, 52 to 61 fps batched).

Also found: under AOT an `ItemsPanelTemplate` read from resources in C# fails its cast on WinUI (set the panel in XAML). Not verified:
pointer pan/zoom/drag by hand (the benchmark drives the same view-model methods), Avalonia on macOS or Linux.
