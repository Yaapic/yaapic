# M9-102: ViewModel: "default" input choice and collapsible mapping sections

Status: done
Platform: any
Depends on: M9-98

## Goal

The view-model half of defects 4 and 5 of M9-26 (`docs/screenshots/m9/README.md`): an input of a sub-flow node that has no mapping
shows "Default: …" (or "Not mapped" when required) in its source combo box instead of a blank box, and the Inputs and Outputs mapping
sections of the sub-flow inspector can be collapsed so the Outputs table is reachable without a long scroll at 1440 × 900.

## Design decisions

- Read first: ADR 0037 "Editor"; M9-97, M9-98; `src/Yaapic.ViewModels/Flows/FlowSubFlowRows.cs` (`FlowInputMappingViewModel`),
  `FlowInspectorViewModel.SubFlow.cs` (`InputRows`, `OutputRows`, how rows are rebuilt on node change), `FlowInspectorTypes.cs`
  (`FlowChoice`), `FlowRows.cs` (`FlowCheckViewModel.Sources`), the WinUI and Avalonia `OnInputSourceLoaded`/`OnInputSourceChanged`.
- **Unmapped choice**: `FlowInputMappingViewModel.SourceChoices` (instance, `IReadOnlyList<FlowChoice>`): a first choice with
  `Value = ""` (`UnmappedValue` public const) and the text `flows.inspector.useDefault` "Default: {0}" / "Par défaut : {0}" (the
  declared default, `""` shown as `""`) when the input has a default, else `flows.inspector.notMapped` "Not mapped" / "Non associé"
  (required or stale rows); then `FlowCheckViewModel.Sources`. The static `Sources` property of the row is removed (the views switch to
  `SourceChoices` in M9-104 / M9-107; until then keep it compiling by updating both views' `ItemsSource` and the loaded handler to
  `c.Value == (row.Source ?? FlowInputMappingViewModel.UnmappedValue)` in this card: a one-line change per platform, no layout change).
- Choosing the unmapped choice (the views write `Source = ""`; `OnSourceChanged` turns `UnmappedValue` into `null`) sets `Source = null` and `Name = ""` (one change notification each, the mapping disappears from the
  definition through `ToAssignment`). `IsValueEnabled => IsMapped` (new, `NotifyPropertyChangedFor` on `Source`) disables the value box.
- **Sections**: `FlowInspectorViewModel` gains `IsInputsExpanded` and `IsOutputsExpanded` (`[ObservableProperty]`) and
  `InputsHeader` / `OutputsHeader` texts `flows.inspector.inputsCount` "Inputs ({0})" / "Entrées ({0})" and
  `flows.inspector.outputsCount` "Outputs ({0})" / "Sorties ({0})". When the inspector shows another flow node (or the called flow
  changes), `IsInputsExpanded` = any input row is stale or required and unmapped, or there are at most 2 input rows;
  `IsOutputsExpanded` = `true`. A user toggle lasts until the next node change.

## Out of scope

Layout and controls (M9-104 WinUI, M9-107 Avalonia); the flow-mode Inputs and Outputs tables (interface editor) are unchanged.

## Acceptance criteria

- [x] `tests/Yaapic.ViewModels.Tests/Flows/FlowSubFlowViewModelTests.cs`: an unmapped input with default `alice` lists "Default: alice"
  first; a required unmapped input lists "Not mapped"; choosing the first choice on a mapped row removes the mapping from the canvas
  definition and disables the value box; French texts.
- [x] Section rules: 3 mapped optional inputs → inputs collapsed, outputs expanded; one required unmapped input among 3 → expanded; a
  stale row → expanded; headers show the counts.
- [x] WinUI and Avalonia still build and the source combo box of an unmapped row shows the first choice (manual check or note). Builds verified; not run visually (the combo shows the first choice through the loaded handler).
- [x] Localization tests green; 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(flows): show the default of unmapped sub-flow inputs and collapsible mapping sections`
