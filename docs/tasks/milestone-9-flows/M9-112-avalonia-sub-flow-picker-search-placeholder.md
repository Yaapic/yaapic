# M9-112: Avalonia: "Search flows" placeholder in the sub-flow inspector

Status: todo
Platform: unix
Depends on: M9-111

## Goal

The Avalonia counterpart of M9-111: the flow search box of the sub-flow inspector is labelled "Search flows" instead of "Flow", so it
no longer reads as an empty Flow picker under the selected flow name.

## Design decisions

- Read first: M9-111 (Cause and Notes); `src/Yaapic.App.Avalonia/Views/FlowsView.axaml`, the sub-flow `AutoCompleteBox
  x:Name="FlowSearch"` (about line 300) and the request one (`RequestSearch`, about line 280) as the model.
- Set `PlaceholderText` and `AutomationProperties.Name` of `FlowSearch` to `{x:Static loc:Strings.FlowsInspectorFlowSearch}` (added by
  M9-111). Nothing else changes: the "Flow" heading, the `Inspector.SelectedFlowChoice.Name` text and the code-behind stay.
- Compiled bindings only.

## Out of scope

Strings (M9-111); screenshots (WinUI only); the search text kept when switching nodes.

## Acceptance criteria

- [ ] AOT publish of `Yaapic.App.Avalonia` for the host RID: 0 IL2xxx/IL3xxx warnings; the exe starts and exits cleanly.
- [ ] Runtime check on macOS or Linux: the sub-flow box reads "Search flows" and choosing a flow still updates the node; if not
  possible, say so in Notes and tick only the build and AOT items.
- [ ] 0 warnings, all tests green; no process left running.

## Suggested commit message

`fix(avalonia): label the sub-flow picker search box "Search flows"`
