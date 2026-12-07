# M9-20: WinUI: flow canvas control

Status: done
Platform: windows
Depends on: M9-03, M9-15

## Goal

`FlowCanvas`, the WinUI control that draws a `FlowCanvasViewModel` (grid, edges, nodes, ports, pending edge, run badges) and forwards
pointer and key events to it. No interaction logic in the control.

## Design decisions

- Read first: ADR 0031 ("Canvas geometry", "Editor interaction", "Native AOT risks"); `docs/spikes/m9-flows.md` (the node host and edge
  technique chosen by M9-03; if it differs from this card, follow the spike and say so in Notes); M9-15 (members);
  `src/Yaapic.App.WinUI/Views/LineChart.cs` (shapes from code, brushes from resources), `BrushMap`, `ListMap`, the design tokens
  (accent, ok, error, warning, muted, card and border brushes).
- `src/Yaapic.App.WinUI/Views/FlowCanvas.xaml(.cs)` (`UserControl`, `ViewModel` dependency property of type `FlowCanvasViewModel?`):
  - Layers in one clipped `Grid`, bottom to top: background (card brush) with a dotted grid every 20 canvas units drawn for the visible
    area only (redrawn on viewport change, dots hidden below zoom 0.5; one `Path` of horizontal lines with a zero-length round dash
    every step, as in the spike); a content `Canvas` transformed by a **composition** `TransformMatrix` on its visual
    (`ElementCompositionPreview.GetElementVisual(content).TransformMatrix = Matrix4x4.CreateScale(Zoom) *
    Matrix4x4.CreateTranslation(OffsetX, OffsetY, 0)`, set from code-behind on viewport changes; **not** a XAML `RenderTransform`, whose
    scale changes re-rasterise every node: 4 fps while zooming in M9-03, 60 fps with the composition matrix; text is slightly soft
    above zoom 1, accepted) holding the edges (one `Path` per `FlowEdgeViewModel`, `PathGeometry` with one `BezierSegment`
    updated in place when `Curve` changes; stroke 2, muted brush, accent when `IsTaken`, accent and 3 when `IsSelected`), the pending
    edge (dashed accent `Path`), and the nodes.
  - Nodes: a `ContentControl`/template per `FlowNodeViewModel` (rounded 8 border, card background, border brush, accent border 2 when
    `IsSelected`; header row: kind glyph, `Title` bold, ellipsis; second line `Summary` muted; port dots 10 × 10 on the left (input) and
    right (outputs) at the `FlowPortViewModel` positions, port labels right-aligned before output dots; run badge top-right (running:
    accent ring, passed: ok check, failed: error cross, error: error exclamation, skipped: muted dash) and `RunCountText`; warning
    glyph with tooltip `WarningText`). Positioned with `Canvas.SetLeft/SetTop` from code-behind on `PropertyChanged` of `X`/`Y`
    (no binding in setters, ADR 0031). Node host: an `ItemsControl` whose `Canvas` panel is set in XAML (M9-03: an `ItemsPanelTemplate`
    read from resources in C# fails its cast under AOT), not an `ItemsRepeater`. `AutomationProperties.Name` = `AccessibleName`. Node containers are created and removed on
    `Nodes` collection changes only.
  - Events: `PointerPressed`/`Moved`/`Released` (capture the pointer on press, release on release or capture lost; positions relative to
    the control; button from `PointerPointProperties`; Ctrl/Shift from `KeyModifiers`), `PointerWheelChanged`
    (`MouseWheelDelta`), `KeyDown` (Delete, arrows, Tab, Ctrl+Z, Ctrl+Y mapped to `FlowKey`; `Handled` from the view model's return),
    `SizeChanged` -> `SetViewportSize`. The control is focusable (`IsTabStop`), focused on press, with a visible focus rectangle.
- No `x:Load`, no reflection, compiled bindings (`x:Bind`) only in templates.

## Out of scope

The Flows view around it (M9-21).

## Acceptance criteria

- [x] AOT publish of `Yaapic.App.WinUI`: 0 IL2xxx/IL3xxx warnings; the exe starts.
- [ ] Runtime check with a debug-only sample page or after M9-21 (record each item PASS / not run in Notes): 300 nodes pan and zoom
  smoothly; drag a node and its edges follow; connect two nodes from a port; wheel zoom about the pointer; Delete and Ctrl+Z; Tab
  moves the selection and the focus rectangle is visible; run badges and taken edges render; dark and light.
- [x] 0 warnings, all tests green.

## Notes

- Files: `Views/FlowCanvas.xaml(.cs)` (layers, viewport, edges, event forwarding), `Views/FlowNodeHost.cs` (the `ItemsControl`, its
  `Canvas` panel set in `FlowCanvas.xaml`), `Views/FlowNodeView.cs` (one node), `Views/FlowCanvasBrushes.cs` (design-token brushes of
  the displayed theme, reapplied on `ActualThemeChanged`).
- Node host as chosen by M9-03 (variant a): the `ItemsControl` creates a code-built `FlowNodeView` container per node (as in the
  spike) instead of a XAML `ContentControl` template; it follows the node's `PropertyChanged` for position, texts, selection, badge and
  warning. No `{Binding}`, no `x:Load`; the only binding is `x:Bind ViewModel.Nodes` on the host's `ItemsSource`.
- Canvas background: `YaapicSurfaceBaseBrush`; node card: `YaapicSurfaceRaisedBrush` (the card brush); grid dots and node border:
  `YaapicBorderDefaultBrush`; muted: `YaapicTextSecondaryBrush`; ok / error / warning: `YaapicSuccessBrush` / `YaapicDangerBrush` /
  `YaapicWarningBrush`. Port dots are muted.
- Deviation: the content layer is `IsHitTestVisible="False"`. XAML hit testing ignores the composition `TransformMatrix`, so a
  hit-testable content layer would route pointer events and tooltips to elements at their untransformed place. The view model
  hit-tests every press itself, so interaction is unaffected, but the warning glyph cannot show a pointer tooltip: `WarningText` is
  the node's `AutomationProperties.HelpText` instead. If a tooltip is wanted, M9-26 can try the `UIElement.Scale`/`Translation`
  facades (hit-tested, not measured by M9-03).
- The canvas has no accessible name of its own: the Flows view (M9-21) names it. Tab is handled by the view model while the flow has
  nodes, so keyboard focus leaves the canvas with the other focusable controls of the view (not with Tab from inside the canvas).
- On pointer capture loss during a gesture, the control forwards `PointerReleased` at the last position so a drag or connection ends.
- Runtime check: not run. The control is not shown anywhere until M9-21 (no debug sample page added); every item (300 nodes pan/zoom,
  node drag, connect, wheel zoom, Delete/Ctrl+Z, Tab and focus rectangle, badges and taken edges, dark and light) is left to M9-21 and
  the visual verification card M9-26. Verified here: Release build 0 warnings, full test suite green, AOT publish (`-r win-x64`) with 0
  IL2xxx/IL3xxx warnings, and the published exe starts (main window up after 8 s, then killed).

## Suggested commit message

`feat(winui): add the flow canvas`
