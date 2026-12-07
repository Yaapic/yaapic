# M9-104: WinUI: results panel, step reveal and sub-flow inspector fixes

Status: todo
Platform: windows
Depends on: M9-100, M9-101, M9-102

## Goal

Close defects 2 to 5 of M9-26 (`docs/screenshots/m9/README.md`) in the WinUI Flows view, using the view-model work of M9-101 and
M9-102 (defect 1 needs no view change: the canvas draws the curves of M9-100).

## Design decisions

- Read first: M9-21, M9-99, M9-26 (Notes), M9-101, M9-102; `src/Yaapic.App.WinUI/Views/FlowsView.xaml(.cs)` (results grid rows 2-3,
  `ResultsPanel`, `ResizeResults`, `OnStepSelected`, `OnInputSourceLoaded`), `Views/FlowNodeView.cs` (`ShowSelection`),
  `Views/FlowNodeHost.cs`, `Views/FlowCanvas.xaml.cs` (`UpdateViewport`), `Themes/Yaapic.Controls.WinUI.xaml` (list item styles).
- **Defect 2, results panel**: the status/summary line becomes a header row with a chevron `Button` bound to `ToggleResultsCommand`
  (accessible name and tooltip `ToggleResultsText`, glyph up/down from `IsResultsExpanded`). When collapsed, the filter/export row, the
  step list, the details and the splitter are collapsed and the panel height is `Auto`; when expanded the panel gets its last height.
  The first height of the session is `min(260, 35 % of the centre column height)` instead of a fixed 260 (the splitter keeps its
  clamp). No canvas change: `SizeChanged` already reaches `SetViewportSize`, which refits a fitted flow (M9-101).
- **Defect 3, step reveal**: `OnStepSelected` is unchanged (the view model now calls `Reveal`). The node selection outline stays
  visible at any zoom: `FlowNodeView.ShowSelection` uses a thickness of `2 / zoom` (at least 2) dip, updated when the canvas zoom
  changes (`FlowCanvas.UpdateViewport` sets a new internal `FlowNodeHost.Zoom`, forwarded to every `FlowNodeView` like `Brushes`; nodes are scaled by the composition matrix, so 2 dip at zoom 0.3 is 0.6 px today). The
  selected step row must show the accent selection indicator of the list item style: find why the M9-26 capture showed none (the
  capture's `scrollto` step may click without selecting, or the `ListView` item style may lack the selected visual state) and fix it in
  the style or in `tools/screenshots/Capture-M9.ps1`; write the cause in Notes.
- **Defect 4**: the input source `ComboBox` binds `ItemsSource` to the row's `SourceChoices` (done minimally by M9-102); the value
  `TextBox` binds `IsEnabled` to `IsValueEnabled`.
- **Defect 5**: the sub-flow inspector's Inputs and Outputs headers and tables move into two `Expander`s (header `InputsHeader` /
  `OutputsHeader`, `IsExpanded` two-way bound to `IsInputsExpanded` / `IsOutputsExpanded`, stretched to the inspector width).
- `x:Bind` only; code-behind forwards events only.

## Out of scope

Avalonia (M9-107); run visuals (M9-105, M9-106); new screenshots (M9-110).

## Acceptance criteria

- [ ] AOT publish of `Yaapic.App.WinUI`: 0 IL2xxx/IL3xxx warnings; the exe starts.
- [ ] Manual check on the published exe with the `flows` seed of `tools/screenshots/Capture-WinUI.ps1` at 1440 × 900 (each item PASS /
  not run in Notes): the backward "Each user" edge stays near its nodes; collapsing the results after Fit makes the flow larger and
  readable; clicking the failed "Check created" row highlights the row and shows the node selected at 100 %; the "user" input of "Log
  in" shows "Default: …"; collapsing Inputs shows the Outputs table without scrolling; dark, light and French.
- [ ] 0 warnings, all tests green.

## Suggested commit message

`fix(winui): collapsible flow results, visible step selection and sub-flow inspector sections`
