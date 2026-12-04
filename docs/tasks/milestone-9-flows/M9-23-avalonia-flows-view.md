# M9-23: Avalonia: Flows view and rail entry

Status: todo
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

- [ ] AOT publish of `Yaapic.App.Avalonia` for the host RID: 0 IL2xxx/IL3xxx warnings; the exe starts and exits cleanly.
- [ ] Runtime check on macOS or Linux (the M9-21 smoke list and the M9-99 sub-flow list); if not possible, say so in Notes and tick only the build and AOT items.
- [ ] 0 warnings, all tests green.

## Suggested commit message

`feat(avalonia): add the Flows view`
