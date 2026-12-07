# M9-21: WinUI: Flows view and rail entry

Status: done
Platform: windows
Depends on: M9-16, M9-18, M9-19, M9-20

## Goal

The WinUI Flows section: the list, toolbar, canvas, inspector and results panel in the main window, reached from the rail and the
palette (ADR 0031, "Main window section"; ADR 0023).

## Design decisions

- Read first: ADR 0023, ADR 0031; M6-77, M6-78 (rail entries and views in the main area); M9-16 to M9-19 (members, strings);
  `src/Yaapic.App.WinUI/MainWindow.xaml(.cs)`, `Views/MockServersView.xaml` (list + editor layout, Save and dirty marker),
  `Views/RunnerView.xaml` (results rows, filter, details, export buttons), `Views/CodeEditorView.xaml`, `design/xaml/Yaapic.Icons.WinUI.xaml`.
- Icon: add `YiFlow` to `design/xaml/Yaapic.Icons.WinUI.xaml` **and** `Yaapic.Icons.Avalonia.axaml` (same path data, 24 × 24 stroke
  style of the kit): `M3 5h6v4H3zM15 15h6v4h-6zM9 7h3a2 2 0 0 1 2 2v6a2 2 0 0 0 2 2` (two boxes joined by a connector; adjust only if it
  renders badly, and record the final data in Notes). If the kit has an SVG source or a design-token test, update it too (ADR 0006).
- Rail (`MainWindow.xaml`): a Flows entry between Runner and Load test, as the other automation entries (`ShowFlowsCommand`,
  `IsFlowsSection` highlight, tooltip and accessible name `flows.title`).
- Main area: `<v:FlowsView ViewModel="{x:Bind ViewModel.Flows, Mode=OneWay}" Visibility="{x:Bind p:VisibilityMap.WhenTrue(ViewModel.IsFlowsSection), Mode=OneWay}"/>`,
  created once and only hidden (M6-78 rule). Ctrl+W/Ctrl+S already do nothing outside the requests section.
- `Views/FlowsView.xaml(.cs)`, columns 180 / * / 260:
  1. List: New, Duplicate, Delete buttons; `ListView` of flows (name, dirty dot); empty state `flows.empty` with a New button.
  2. Centre: toolbar (Run/Stop, Keep variable values check box, Save with dirty marker, Undo, Redo, "Add node" `DropDownButton` with the
     eight kinds, Fit, zoom out / `ZoomText` / zoom in, 100 %); the `FlowCanvas`; a horizontal splitter; the results panel (hidden until
     `HasResult`): status and summary, filter chips, step rows (index, outcome badge, node name, kind, port, status, duration), details of
     the selected step (tests, console lines, error), Export JSON / Export JUnit.
  3. Inspector by `Mode`: flow (name, variables grid, issues list with severity icons, clicking an issue selects the node), node (name,
     kind, settings per kind: request picker with a search `AutoSuggestBox` and "Open request"; script language segmented control and
     the shared code editor; check rows with source/operator `ComboBox`es, name, value, enabled, label for assert; for-each fields;
     delay number box; assignment rows; "Next node" pickers; Delete), edge (name and Delete). Scrolls vertically.
- Code-behind forwards events only.
- Layout at 900 × 600: the centre keeps at least 360 dip; if it clips, the inspector becomes 220 dip (record in Notes).

## Out of scope

Avalonia (M9-22, M9-23); docs and screenshots (M9-25, M9-26).

## Acceptance criteria

- [x] AOT publish of `Yaapic.App.WinUI`: 0 IL2xxx/IL3xxx warnings; the exe starts.
- [x] Manual smoke on the published exe (UI Automation or by hand; each item PASS / not run in Notes): rail entry and palette entries
  show the view; create a flow, add a request node (picker), a condition and an assert, connect them on the canvas and with the "Next
  node" pickers, save (file appears under `flows/`), run against a local server: badges, taken edges, rows, details, both exports;
  unsaved edits prompt on switching flows and on close; "Open request" shows the request tab; Stop during a delay node; dark, light and
  French.
- [x] 0 warnings, all tests green.

## Notes

- Icon: `YiFlow` was already in both kits (`design/xaml/Yaapic.Icons.WinUI.xaml`, `Yaapic.Icons.Avalonia.axaml`) with the kit's own
  data, which matches `design/icons/*/flow.svg`: `M3.5 4.5h5v5h-5zM15.5 14.5h5v5h-5zM8.5 7h3.5a2 2 0 0 1 2 2v6a2 2 0 0 0 1.5 2`. Kept
  as is; the rail uses it.
- Layout at 900 × 600: with a 260 dip inspector the centre was about 400 dip and the French toolbar clipped Save and "100 %", so the
  inspector is 220 dip and the first toolbar line is Run/Stop, Save, dirty dot, then "Keep variable values" (the last letters of the
  French label still clip at exactly 900 dip; nothing else does).
- Keyboard: the canvas keeps Tab while it has nodes (M9-20), and the ADR names no way out, so Escape (Shift+Escape backwards) moves the
  focus to the next (previous) control; the canvas accessible name says so (`flows.canvas`). New strings: `flows.undo`, `redo`,
  `addNode`, `fit`, `zoomIn`, `zoomOut`, `zoomReset`, `canvas`, `issues`, `resizeResults`, `steps`.
- The results panel shows from the first step of a run (`IsRunning` or `HasResult`), not only once `HasResult`, so the rows stream in
  and Stop during a delay leaves the partial rows. The splitter height is not remembered between sessions.
- Accessibility: the flow list items, step rows, issues and picker entries exposed their type name to UI Automation; the view models
  now override `ToString` with their display text.
- Manual smoke on the AOT-published exe (UI Automation through `tools/screenshots/Capture-WinUI.ps1`, loopback stub on 5199):
  rail entry shows the view PASS; palette entries not run (covered by the M9-19 view-model tests); create a flow PASS (file appears
  under `flows/`); add request (picker search "List" -> "List users"), condition, assert PASS; connect with the "Next node" pickers
  PASS (edges in the saved YAML); connect by dragging on the canvas not run (no drag step in the driver); save PASS; run against the
  stub PASS (Completed, 4 rows Passed, port and status columns, badges on the canvas); details of a step not run; Export JSON and
  Export JUnit PASS (files written); unsaved edits prompt on switching flows PASS and on close PASS (Save / Don't save / Cancel);
  "Open request" shows the "List users" request tab PASS; Stop during a 5 s delay node PASS ("Stopped" after 1.8 s); dark PASS,
  light PASS, French PASS (screenshots only; the formal visual pass is M9-26).

## Suggested commit message

`feat(winui): add the Flows view`
