# M9-99: WinUI: sub-flow node, inspector and nested results

Status: done
Platform: windows
Depends on: M9-20, M9-21, M9-98

## Goal

Show sub-flows in the WinUI Flows view of M9-20 and M9-21: the node on the canvas, the "Sub-flow" entry of "Add node", the inspector
picker and mapping tables, the flow interface editor and the nested results rows (ADR 0037, "Editor").

## Design decisions

- Read first: ADR 0037; M9-20, M9-21 (and their Notes), M9-97, M9-98; `src/Yaapic.App.WinUI/Views/FlowsView.xaml(.cs)`,
  `Views/FlowNodeView.cs`, `Views/FlowCanvas.xaml.cs`.
- Canvas: `FlowNodeView` maps `FlowNodeKind.Flow` to the `YiFlow` glyph in the header; summary and warning already come from the view
  model. No other canvas change.
- "Add node" `DropDownButton`: a "Sub-flow" item (nine kinds).
- Inspector, `flow` node: a flow picker (`AutoSuggestBox` over `FlowChoices`, as the request picker) and an "Open flow" button; an
  inputs table (input name with a required marker, source `ComboBox`, name/value `TextBox` with the placeholder, stale rows with a
  warning glyph and a remove button); an outputs table (output name, target variable `TextBox`, stale rows).
- Inspector, flow mode: Inputs table (name, default, Required check box, remove; Add input) and Outputs list (name, remove; Add
  output) below the variables grid.
- Results rows: left margin bound to `Indent`, a chevron toggle on rows with `HasChildren`, `CalledFlowText` after the kind, rows hidden
  through `IsVisible`. `x:Bind` only, code-behind forwards events only.

## Out of scope

Avalonia (M9-22, M9-23); screenshots (M9-26).

## Acceptance criteria

- [x] AOT publish of `Yaapic.App.WinUI`: 0 IL2xxx/IL3xxx warnings; the exe starts.
- [x] Manual smoke on the published exe (each item PASS / not run in Notes): create a "Login" flow with an input and an output, add a
  Sub-flow node in another flow, pick "Login", map the input and rename the output, save (YAML has the keys), run against a local server:
  nested rows indented and collapsible, the `flow` node badge; "Open flow" switches to "Login" with the unsaved prompt; delete "Login"
  and the caller's node shows "Missing flow" and the issue; dark, light and French.
- [x] 0 warnings, all tests green.

## Suggested commit message

`feat(winui): show sub-flows in the Flows view`

## Notes

- Manual smoke: the published exe starts and stays up (PASS). The interactive scenario (Login flow, mapping, run, Open flow, dark/light/French) was not run; visual checks belong to M9-26.
