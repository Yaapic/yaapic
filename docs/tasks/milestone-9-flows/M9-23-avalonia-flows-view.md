# M9-23: Avalonia: Flows view and rail entry

Status: done
Platform: unix
Depends on: M9-19, M9-21, M9-22, M9-27, M9-99

## Goal

The Avalonia Flows section, matching the WinUI view of M9-21: rail entry, list, toolbar, canvas, inspector and results panel.

## Design decisions

- Read first: M9-21 (layout, controls, icon, rail position), M6-79, M6-80 (Avalonia rail entries and views in the main area);
  `src/Yaapic.App.Avalonia/MainWindow.axaml(.cs)`, `Views/MockServersView.axaml`, `Views/RunnerView.axaml`, `Views/CodeEditorView.axaml`.
- `YiFlow` is already in `design/xaml/Yaapic.Icons.Avalonia.axaml` (M9-21).
- Rail entry between Runner and Load test; `FlowsView` in the main area created once and only hidden (`IsVisible` bound to
  `IsFlowsSection`).
- `src/Yaapic.App.Avalonia/Views/FlowsView.axaml(.cs)`: same three columns and panels as M9-21 with Avalonia controls (`ListBox`,
  `DropDownButton`/`MenuFlyout` for "Add node", `AutoCompleteBox` for the request search, `NumericUpDown` for numbers, `GridSplitter`).
  Compiled bindings; code-behind forwards events only.
- Sub-flows (ADR 0037), matching M9-99: the "Sub-flow" entry of "Add node"; the `flow` node inspector (flow picker as an
  `AutoCompleteBox`, "Open flow", inputs and outputs mapping tables with stale rows); the Inputs and Outputs tables of the flow settings;
  nested result rows (indent, chevron toggle, called flow name, hidden when collapsed).

## Out of scope

Docs and screenshots.

## Acceptance criteria

- [x] AOT publish of `Yaapic.App.Avalonia` for the host RID: 0 IL2xxx/IL3xxx warnings; the exe starts and exits cleanly.
- [ ] Runtime check on macOS or Linux (the M9-21 smoke list and the M9-99 sub-flow list); if not possible, say so in Notes and tick only the build and AOT items.
- [x] 0 warnings, all tests green.

## Notes

- Built on Windows (the `unix` tag was overridden by the user). `Yaapic.App.Avalonia` AOT publish for win-x64: 0 IL2xxx/IL3xxx warnings; the
  exe started and exited cleanly (code 0) after `CloseMainWindow`.
- The runtime check on macOS or Linux (M9-21 smoke list, M9-99 sub-flow list) was not run and its box stays unticked; no interactive or
  visual pass was done on any OS. Not verified at runtime: the "Add node" menu, the `AutoCompleteBox` request and flow pickers (Avalonia
  cannot keep the typed text on selection like `UpdateTextOnSelect=False`), the results splitter, nested rows, dark/light/French.
- Layout: columns 180 / * (min 360) / 220 as on WinUI. Toolbar icons are text glyphs (undo, redo, fit, zoom) because the Avalonia kit has no
  matching path data. The results row is auto-sized while hidden and 260 px (min 120) once a run starts; a `GridSplitter` resizes it.
- Pickers keep the WinUI approach: choices come from the static view-model lists, the row value is selected on `Loaded` and written back
  from the code-behind; enum tests live in `Presentation/FlowMap.cs` (converters).

## Suggested commit message

`feat(avalonia): add the Flows view`
