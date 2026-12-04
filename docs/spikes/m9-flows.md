# Spike M9-03: flow canvas on WinUI and Avalonia under Native AOT

Programs: [`docs/spikes/m9-flows/`](m9-flows/) (throwaway, not in `Yaapic.sln`, own empty `Directory.Build.props` and
`Directory.Packages.props`, `PublishAot=true`):

- `Shared/SpikeModel.cs`: the hand-written view model linked into both programs (`NodeVm` with `X`/`Y` and
  `INotifyPropertyChanged`, `EdgeVm` with the ADR 0031 Bézier, `CanvasVm` with zoom 0.25 to 2 and offset, pan, wheel zoom about the
  pointer, node drag), the fixed-seed graph (300 nodes of 200 × 64 with two text lines and three port dots, 400 edges, node 0 has 20
  attached edges), the frame statistics and the scripted benchmark.
- `WinUiCanvas/`: `WinUiCanvas [a|b] [--comp|--hybrid] [--interactive] [--out file] [--show zoom]`.
- `AvaloniaCanvas/`: `AvaloniaCanvas [--per-edge] [--interactive] [--out file] [--show zoom]`.

Both draw a dotted grid every 20 units in screen space for the visible area (hidden below zoom 0.5), pan by dragging the background,
zoom with the wheel about the pointer and drag a node with its edges, through the same view-model methods.

## Benchmark

After the first frame and a 2-second warm-up (the first layout of 300 nodes is start-up cost), a 16 ms `DispatcherTimer` runs three
5-second phases: **pan-zoom** (offset moving continuously, zoom sweeping 0.25 to 2 and back every 2 s, a new viewport every tick),
**wheel** (bursts of 10 wheel notches 50 ms apart about the window centre, then 0.5 s without input, in then out), **drag** (zoom 1,
node 0 with its 20 edges moved along an ellipse every tick).

Frame time = interval between two frame callbacks (`CompositionTarget.Rendering` on WinUI, `TopLevel.RequestAnimationFrame` on
Avalonia); fps = frames / phase time; "update" = time spent in the timer tick changing the view model (property-changed handlers
included, layout and rendering not). Avalonia's frame callback can fire more often than the 60 Hz display, so its fps can exceed 60.

## Machine

13th Gen Intel Core i7-13700H, 63.8 GiB RAM, Intel Iris Xe (display) + NVIDIA RTX 4060 Laptop, 2400 px wide display at 60 Hz and
150 % scale, Windows 11 10.0.26300, .NET SDK 11.0.100, Windows App SDK 2.6.5, Avalonia 12.1.5. The WinUI window is 1600 × 1000 px
(`AppWindow.MoveAndResize`, physical pixels), the Avalonia window 1600 × 1000 dip (2400 × 1500 px): Avalonia draws about 2.25 times
more pixels.

## Native AOT

| Program | Publish (`-r win-x64 -p:PublishAot=true`, clean) | IL2xxx/IL3xxx | Trimming roots / `DynamicDependency` | AOT exe ran every step |
|---|---|---:|---|---|
| WinUiCanvas | 0 warnings, 5.4 MB exe (+ self-contained Windows App SDK) | 0 | none | yes (a, b, every transform mode; exit code 0) |
| AvaloniaCanvas | 0 warnings, 16.8 MB exe | 0 | none | yes (both edge modes; exit code 0) |

The Avalonia publish prints two `ILC:` notes from Avalonia.Win32 itself (`CreateTargetForHwnd ... will always throw because:
UnmanagedCallersOnly attribute specified on method with non-blittable parameters`, DirectComposition, not used by default); they are
not warnings and the exe runs.

One AOT pitfall found on WinUI: an `ItemsPanelTemplate` read from resources in C#
(`(ItemsPanelTemplate)Application.Current.Resources[...]`) comes back as a `FrameworkTemplate` under AOT and the cast throws
`InvalidCastException` (it works under JIT). Setting the panel in XAML (a style or the control's own XAML) avoids it, with no root.
Compiled bindings of `Canvas.Left`/`Canvas.Top` in an Avalonia `ItemContainerTheme` work under AOT.

## Results (Native AOT exe)

Median / 95th percentile frame time in ms, fps in brackets.

### WinUI

| Variant | Content transform | pan-zoom | wheel | drag (20 edges) |
|---|---|---|---|---|
| (a) ItemsControl + Canvas, `Canvas.SetLeft/SetTop` from code | XAML `CompositeTransform` | 212 / 1038 (4) | 16.7 / 374 (20) | 16.7 / 20.8 (55) |
| (b) ItemsRepeater + X/Y `VirtualizingLayout` | XAML `CompositeTransform` | 148 / 586 (6) | 16.7 / 588 (18) | 21.2 / 28.9 (50) |
| (a) | composition `TransformMatrix` on a host element | 16.7 / 17.1 (60) | 16.7 / 16.9 (60) | 16.7 / 17.0 (60) |
| (b) | composition `TransformMatrix` on a host element | 16.7 / 17.0 (60) | 16.7 / 17.0 (60) | 22.1 / 28.8 (59) |
| (a) | hybrid: composition while changing, committed to the XAML transform 150 ms later | 16.7 / 17.4 (60) | 16.7 / 17.6 (38), commits up to 451 ms | 16.7 / 17.3 (52) |
| (b) | hybrid | 16.7 / 17.4 (60) | 16.7 / 56.4 (36), commits up to 434 ms | 22.3 / 28.7 (48) |

Update cost per tick: 0.2 to 0.5 ms for a viewport change (grid rebuild included), about 0.1 ms for a drag step (node position and
20 `BezierSegment`s updated in place). First frame 200 to 310 ms after process start.

- Changing the scale of a XAML `RenderTransform` makes WinUI re-rasterise every text and shape of the 300 nodes and 400 paths: 200 ms
  or more per zoom step. Diagnosis runs: without the grid the same; at a fixed zoom (pan only) 22 to 25 ms median and 59 fps. So the
  grid and the edges are not the problem; the XAML scale change is.
- A composition `TransformMatrix` on a host element above the content (`ElementCompositionPreview.GetElementVisual(host)`) scales
  the already-rasterised content on the GPU: a steady 60 fps. The cost: the content stays rasterised at zoom 1, so text is slightly
  soft above zoom 1 (screenshots at zoom 2: readable, a little blurred; below 1 it is downsampled cleanly).
- The hybrid gives crisp text after each gesture but every commit freezes the UI 400+ ms: rejected.
- Setting `UIElement.RasterizationScale = 2 × XamlRoot.RasterizationScale` on the content (to stay crisp under the composition zoom)
  left the window black and the benchmark never ended: rejected, not investigated further.
- The dotted grid as one `Path` of horizontal lines with a zero-length round dash every grid step renders correctly and costs nothing
  measurable.

### Avalonia

| Variant | Edges | pan-zoom | wheel | drag (20 edges) |
|---|---|---|---|---|
| (a) ItemsControl + Canvas, compiled `Canvas.Left/Top` bindings, `MatrixTransform` | one `DrawGeometry` per edge (400 `StreamGeometry`) | 84 / 300 (9) | 18.4 / 334 (9) | 83.5 / 117 (11) |
| (a) | two geometries: static edges, edges of moving nodes | 16.7 / 33.5 (58), 16.9 / 33.6 (52) | 16.1 / 31.4 (66), 16.4 / 31.6 (66) | 16.6 / 33.5 (61), 19.8 / 33.7 (47) |

(Two runs for the chosen technique.) Update cost: under 0.3 ms per tick. First frame 140 to 260 ms after process start.

- Without edges the same program runs at 113 to 124 callbacks per second; with 400 separate `DrawGeometry` calls it drops to about
  10 fps whatever the grid. Drawing every edge in one `StreamGeometry` gives 51 fps in pan-zoom but 38 fps in drag (the whole
  geometry is rebuilt on each move); keeping the edges of the nodes being moved in a second geometry (the static one is rebuilt only
  when a node starts moving) gives 52 to 61 fps everywhere, with some frames at 33 ms.
- The nodes on the transformed `ItemsControl` are not a cost: zoom does not re-rasterise them per frame the way WinUI does.

## Decisions

1. **WinUI node host: variant (a)**, as planned: an `ItemsControl` whose panel is a `Canvas` (set in XAML), node containers positioned
   with `Canvas.SetLeft/SetTop` from code-behind on `PropertyChanged`. Variant (b) drags at 21 to 22 ms median instead of 16.7 ms
   (its layout arranges all 300 items on every move, there is no scroll viewer to virtualise against) and brings nothing.
2. **Avalonia node host: variant (a)**, as planned: `ItemsControl` + `Canvas` panel, compiled `Canvas.Left`/`Canvas.Top` bindings in
   the item container theme, `MatrixTransform` on the content root.
3. **WinUI edges stay `Path` elements**, as planned: one `Path` per edge with a `PathGeometry`/`BezierSegment` updated in place (drag at
   60 fps, 0.1 ms per step). No `ShapeVisual`.

**Differences from the plan** (M9-20, M9-22 and ADR 0031 updated):

- **WinUI viewport transform:** not a XAML `CompositeTransform` (4 fps while zooming) but a composition `TransformMatrix`
  (`Matrix4x4.CreateScale(zoom) * Matrix4x4.CreateTranslation(offsetX, offsetY, 0)`) on the visual of a host element that holds the
  edges and the node host, set from code-behind on viewport changes. Text is slightly soft above zoom 1; accepted.
- **Avalonia edges:** not one `DrawGeometry` per edge (10 fps) but one `StreamGeometry` for every edge not attached to a moving node,
  rebuilt only when that set changes, plus one `StreamGeometry` for the edges attached to the nodes being dragged, rebuilt on each
  move. Selected, taken and pending edges (other strokes) are drawn as their own geometries on top.
- **WinUI, AOT:** never read an `ItemsPanelTemplate` from resources in C#; set the panel in XAML.

## Not verified

- Pan, wheel zoom and node drag with a real mouse were not exercised by hand; the benchmark drives the same view-model methods the
  pointer handlers call, and the handlers themselves only forward deltas.
- Avalonia on macOS or Linux (only run on Windows here).
- Light theme, high-contrast and accessibility of the nodes (out of the spike's scope).
