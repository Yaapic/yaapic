# M9-111: WinUI: "Search flows" placeholder in the sub-flow inspector

Status: todo
Platform: windows
Depends on: M9-110

## Goal

Close the defect left open by M9-110 (`docs/screenshots/m9/README.md`, "Still open"): in the sub-flow inspector, the box under the
"Flow" heading shows "Flow" while the node calls "Login", so it reads as an empty Flow combo box.

## Cause (found while writing this card)

It is a label bug, not a selection bug. The view model is right: `FlowInspectorViewModel.LoadSubFlow`
(`src/Yaapic.ViewModels/Flows/FlowInspectorViewModel.SubFlow.cs`) sets `SelectedFlowChoice` to the called flow, and the views
already show its name in the small code-style `TextBlock` under the heading ("Login" is visible in `inspector-subflow-light.png`).
The box below it is not a combo box: it is the flow **search** box (`AutoSuggestBox x:Name="FlowSearch"`, `UpdateTextOnSelect="False"`,
text empty after a node change). Its `PlaceholderText` and `AutomationProperties.Name` reuse `Strings.FlowsInspectorFlow` ("Flow"), so
the empty search box looks like an unset Flow picker. The request picker just above has the same layout but uses its own
`Strings.FlowsInspectorRequestSearch` ("Search requests"), which is why it does not show the defect (`inspector-request-*`).

Both UIs are affected: WinUI `src/Yaapic.App.WinUI/Views/FlowsView.xaml` (the sub-flow `AutoSuggestBox`, about line 415) and Avalonia
`src/Yaapic.App.Avalonia/Views/FlowsView.axaml` (the sub-flow `AutoCompleteBox`, about line 300). No view-model change is needed.

## Design decisions

- Read first: this card's Cause; `src/Yaapic.Localization/strings.en.json` / `strings.fr.json` (`flows.inspector.requestSearch`,
  `flows.inspector.flow`), `Yaapic.Localization.csproj` (comment on how `Strings.g.cs` is regenerated), the WinUI request and flow
  pickers in `FlowsView.xaml`.
- New key `flows.inspector.flowSearch`: "Search flows" / "Rechercher un flux", next to `flows.inspector.requestSearch`; regenerate
  `Strings.g.cs` the documented way (`YAAPIC_UPDATE_SNAPSHOTS=1` on the Localization tests), never by hand. It is shared by M9-112.
- WinUI: the flow `AutoSuggestBox` takes `Strings.FlowsInspectorFlowSearch` for `PlaceholderText` and `AutomationProperties.Name`,
  like the request picker. The "Flow" heading and the `SelectedFlowChoice.Name` text stay as they are.
- Screenshots: retake only `inspector-subflow-dark.png` and `inspector-subflow-light.png` with `tools/screenshots/Capture-M9.ps1`
  (same seed and size, 1440 × 900). In `docs/screenshots/m9/README.md`, replace the "Still open" paragraph by a sixth fixed defect
  ("Sub-flow picker placeholder", fixed in M9-111 with its commit, Avalonia in M9-112). `docs/wiki/Flows.md` line about the sub-flow
  node: mention **Search flows** the way the Request row mentions **Search requests**.

## Out of scope

Avalonia (M9-112); the search text kept when switching nodes (the box text is not reset from `FlowSearch`; same for the request
picker); any change to `SelectedFlowChoice` or `FlowChoices`.

## Acceptance criteria

- [ ] `flows.inspector.flowSearch` in both catalogues, `Strings.g.cs` regenerated, Localization tests green.
- [ ] WinUI sub-flow inspector: the box under "Login" reads "Search flows" (French: "Rechercher un flux"); Narrator name the same;
  choosing a flow from the list still updates the node and the name above.
- [ ] `inspector-subflow-*` retaken, README and wiki updated.
- [ ] AOT publish of `Yaapic.App.WinUI`: 0 IL2xxx/IL3xxx warnings; no process left running; 0 warnings, all tests green.

## Suggested commit message

`fix(winui): label the sub-flow picker search box "Search flows"`
