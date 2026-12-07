# M9-107: Avalonia: results panel, step reveal and sub-flow inspector fixes

Status: todo
Platform: unix
Depends on: M9-104

## Goal

The Avalonia counterpart of M9-104: defects 2 to 5 of M9-26 (`docs/screenshots/m9/README.md`) closed in the Avalonia Flows view with
the view-model work of M9-101 and M9-102. The Avalonia view shares the view models and the canvas geometry, so it shows the same
defects (fixed size results row, blank source combo box, long inspector); defect 1 is already fixed by M9-100.

## Design decisions

- Read first: M9-23, M9-104 (same rules; follow its Notes for any deviation found on WinUI); `src/Yaapic.App.Avalonia/Views/FlowsView.axaml(.cs)`
  (`SyncResults`, `ResultsHeight`, `MinResults`, the `GridSplitter`, the step `ListBox` bound to `SelectedStep`, `OnInputSourceLoaded`),
  `Views/FlowNodeView.cs` (`ShowSelection`), `Views/FlowCanvas.axaml.cs` (viewport `RenderTransform`).
- **Results**: header row with a chevron button bound to `ToggleResultsCommand` (`ToggleResultsText` as accessible name and tooltip);
  `SyncResults` also follows `IsResultsExpanded`: collapsed → splitter hidden, the lower rows hidden, row height `Auto`; expanded → the
  last height, the first one being `min(260, 35 % of the centre column height)`.
- **Selection at any zoom**: `FlowNodeView.ShowSelection` uses `2 / zoom` (at least 2) for the border thickness, updated when the canvas
  zoom changes (the node host is scaled by a `MatrixTransform`). The selected step row keeps the accent selection of the list style
  (check that the `ListBoxItem` theme shows `:selected` in dark and light).
- **Inspector**: source `ComboBox` on `SourceChoices`, value `TextBox` `IsEnabled` bound to `IsValueEnabled`; Inputs and Outputs in two
  `Expander`s bound to `IsInputsExpanded` / `IsOutputsExpanded` with `InputsHeader` / `OutputsHeader`.
- Compiled bindings only; code-behind forwards events only.

## Out of scope

Run visuals (M9-108, M9-109); screenshots.

## Acceptance criteria

- [ ] AOT publish of `Yaapic.App.Avalonia` for the host RID: 0 IL2xxx/IL3xxx warnings; the exe starts and exits cleanly.
- [ ] Runtime check on macOS or Linux (the M9-104 manual list); if not possible, say so in Notes and tick only the build and AOT items.
- [ ] 0 warnings, all tests green.

## Suggested commit message

`fix(avalonia): collapsible flow results, visible step selection and sub-flow inspector sections`
