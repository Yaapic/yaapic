# M9-21: WinUI: Flows view and rail entry

Status: todo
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

- [ ] AOT publish of `Yaapic.App.WinUI`: 0 IL2xxx/IL3xxx warnings; the exe starts.
- [ ] Manual smoke on the published exe (UI Automation or by hand; each item PASS / not run in Notes): rail entry and palette entries
  show the view; create a flow, add a request node (picker), a condition and an assert, connect them on the canvas and with the "Next
  node" pickers, save (file appears under `flows/`), run against a local server: badges, taken edges, rows, details, both exports;
  unsaved edits prompt on switching flows and on close; "Open request" shows the request tab; Stop during a delay node; dark, light and
  French.
- [ ] 0 warnings, all tests green.

## Suggested commit message

`feat(winui): add the Flows view`
