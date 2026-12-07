# M9-97: ViewModel: sub-flow node, inspector and flow interface

Status: done
Platform: any
Depends on: M9-92

## Goal

Edit sub-flows in the canvas, inspector and issues view models of M9-15 and M9-16: add a "Sub-flow" node, pick the called flow, map
its inputs and outputs, edit the flow's own interface, and show the new issues (ADR 0037, "Editor").

## Design decisions

- Read first: ADR 0037; M9-15, M9-16; `src/Yaapic.ViewModels/Flows/` (`FlowCanvasViewModel`, `FlowNodeViewModel`, `FlowTexts`,
  `FlowInspectorViewModel`, `FlowInspectorTypes`, `FlowRows`, `FlowIssuesViewModel`).
- Canvas: `void SetFlows(IReadOnlyList<FlowDefinition> flows)` (the saved workspace flows; like `SetRequests`, refreshes summaries and
  warnings); `AddNodeCommand` accepts `FlowNodeKind.Flow`; `flow` node summary = the called flow's name, or `flows.missingFlow` with
  `HasWarning` when the id is unknown (none when `FlowId` is null: the issue list reports it).
- Inspector, node mode for `flow`:
  - `FlowSearch`, `FlowChoices` (`FlowChoice(Guid Id, string Name)`: every flow of `SetFlows` except the edited one, by name, filtered
    by `FlowSearch` ordinal ignoring case), `SelectedFlowChoice` (sets `FlowId`; keeps mapping rows), `OpenFlowCommand` (enabled when
    the id resolves; raises `OpenFlowRequested` with the id).
  - `InputRows` (`FlowInputMappingViewModel`: `InputName`, `IsRequired`, `Placeholder` = the default or `flows.inspector.required`,
    `Source`, `Name`, `IsMapped` (a source is chosen; clearing it removes the row from `node.Inputs`), `IsStale` with
    `flows.inspector.staleInput` and `RemoveCommand` for a row naming an undeclared input): one row per declared input of the called
    flow in declaration order, then stale rows.
  - `OutputRows` (`FlowOutputMappingViewModel`: `OutputName`, `Variable` prefilled with the output name; a value equal to the output
    name is not stored, an empty value is stored as `variable: ''` = not copied; stale rows as inputs).
  - Edits go through `canvas.Apply` with coalesce keys "{nodeId}/inputs/{name}" and "{nodeId}/outputs/{name}".
- Inspector, flow mode: `Inputs` rows (`FlowInterfaceInputViewModel`: `Name`, `Default`, `IsRequired` (checking it sets the default to
  null; unchecking sets ""), `RemoveCommand`), `AddInputCommand` (name "input", "input2", ...), `Outputs` rows (`Name`,
  `RemoveCommand`), `AddOutputCommand`.
- Issues: `FlowIssuesViewModel` gets the flows too (`SetFlows`) and lists `Validate` + `ValidateCalls` + `requestNotFound`; strings
  `flows.issue.*` for the eight new codes, `{0}` = node name (for example `flows.issue.flowNotFound` "'{0}': the called flow no longer
  exists."/"« {0} » : le flux appelé n'existe plus.", `flows.issue.subFlowCycle` "'{0}' calls a flow that calls this flow again."/"« {0} »
  appelle un flux qui rappelle ce flux.", `flows.issue.interfaceName` "An input or output name is empty, padded or used
  twice."/"Un nom d'entrée ou de sortie est vide, entouré d'espaces ou en double."; write the others in the same style).
- Strings (EN and FR): `flows.kind.flow` "Sub-flow"/"Sous-flux", `flows.missingFlow` "Missing flow"/"Flux introuvable",
  `flows.inspector.flow` "Flow"/"Flux", `flows.inspector.openFlow` "Open flow"/"Ouvrir le flux", `flows.inspector.inputs`
  "Inputs"/"Entrées", `flows.inspector.outputs` "Outputs"/"Sorties", `flows.inspector.required` "Required"/"Obligatoire",
  `flows.inspector.default` "Default"/"Valeur par défaut", `flows.inspector.targetVariable` "Into variable"/"Dans la variable",
  `flows.inspector.staleInput` "No longer an input of this flow"/"N'est plus une entrée de ce flux", `flows.inspector.staleOutput` "No
  longer an output of this flow"/"N'est plus une sortie de ce flux", `flows.inspector.addInput` "Add input"/"Ajouter une entrée",
  `flows.inspector.addOutput` "Add output"/"Ajouter une sortie".

## Out of scope

Wiring the flow list, "Open flow" handling and run results (M9-98), views.

## Acceptance criteria

- [x] Tests in `Yaapic.ViewModels.Tests/Flows/`: adding a Sub-flow node; summary with the called name and the missing-flow warning
  after `SetFlows` without it; the picker excludes the edited flow and filters; selecting sets `FlowId`; `OpenFlowCommand` raises its
  event and is disabled for a missing flow; input rows follow the called flow's interface (required marker, placeholder), mapping one
  stores a `FlowAssignment`, clearing the source removes it, a stale row shows and removes; output rows store only renamed or emptied
  targets; flow-mode interface editing (add, rename, required toggle, remove) updates `Definition` with one undo step per field; the
  issues list shows `flowNotFound` and `subFlowCycle` and selecting one selects the node; read-only refuses the new edits.
- [x] Localization tests green; architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(viewmodels): edit sub-flows and flow interfaces`
