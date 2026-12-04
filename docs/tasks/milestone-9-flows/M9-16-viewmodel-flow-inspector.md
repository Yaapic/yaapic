# M9-16: ViewModel: flow inspector and issues

Status: todo
Platform: any
Depends on: M9-15

## Goal

The right-hand inspector of the Flows view: the flow's name and initial variables when nothing is selected, else the selected node's
name, its settings by kind and its "Next node" pickers; plus the validation issues rendered as text (ADR 0031, "Main window section",
"Validation").

## Design decisions

- Read first: ADR 0031; M9-05, M9-15; `src/Yaapic.ViewModels/Mocks/MockConditionViewModel.cs` and how the mock route editor edits its
  condition rows (source/operator pickers, the value box disabled for `exists`/`missing`); the key/value row view model the environment
  editor uses for the variables grid; `src/Yaapic.ViewModels/Scripting/` (language choice of the script editor).
- `src/Yaapic.ViewModels/Flows/FlowInspectorViewModel.cs`, built with the `FlowCanvasViewModel`; listens to `SelectionChanged` and
  `DefinitionChanged`; every edit builds a new `FlowDefinition` and calls `canvas.Apply(flow, coalesceKey)` with the key
  "{nodeId}/{field}" (row edits: "{nodeId}/{field}/{row index}"); refuses edits while `canvas.IsReadOnly`.
  - `Mode`: `FlowInspectorMode` enum `Flow`, `Node`, `Edge` (an edge shows its accessible name and a Delete button only).
  - Flow mode: `FlowName`, `Variables` (key/value rows, add/remove).
  - Node mode, common: `NodeName`, `KindText`, `CanDelete` (not for `start`), `DeleteCommand`.
  - `request`: `RequestSearch`, `RequestChoices` (`FlowRequestChoice(Guid Id, string Path, string Method)`, every request of the resolver
    as "Collection/Folder/Request", filtered by `RequestSearch` (ordinal ignoring case, on the path)), `SelectedRequest`,
    `OpenRequestCommand` (raises `OpenRequestRequested` with the id; the shell opens it in a tab, which shows the requests section).
  - `script`: `ScriptLanguage` (JavaScript, Lua), `ScriptSource` (bound to the shared code editor in the views).
  - `condition`: `Match` (All, Any) and `Checks`; `assert`: `Checks` with `Label`. `FlowCheckViewModel`: `Source`, `Name`, `Operator`,
    `Value`, `Enabled`, `Label`, `IsNameEnabled` (false for `status`), `IsValueEnabled` (`FlowOperators.NeedsValue`), `RemoveCommand`;
    `AddCheckCommand` (defaults: `status`, empty, `equals`, "200").
  - `forEach`: `ForEachSource`, `ForEachName`, `ItemVariable`, `MaxItems` (1 to 10 000; an out-of-range value is not applied and shows
    `flows.maxItemsRange`).
  - `delay`: `DelayMs` (0 to 60 000, same rule).
  - `setVariable`: `Assignments` (`FlowAssignmentViewModel`: `Variable`, `Source`, `Name`, `RemoveCommand`), `AddAssignmentCommand`.
  - `Links`: one `FlowPortLinkViewModel` per output port (`PortLabel`, `Choices` = "(none)" then every node with an input port, the node
    itself included, by title; `SelectedTarget` = the first edge's target; setting it calls `canvas.SetLink`; `HasSeveral` and the muted
    text `flows.severalLinks` when the port has more than one edge).
  - Source and operator pickers list display names (`flows.source.*`, `flows.operator.*`) over the file values.
- `src/Yaapic.ViewModels/Flows/FlowIssuesViewModel.cs`: `IReadOnlyList<FlowIssueRow> Issues` (`Severity`, `Text`, `NodeId`),
  recomputed on `DefinitionChanged` and on `SetRequests`: `FlowValidator.Validate` plus a `requestNotFound` warning per request node whose
  id the resolver does not know; `HasErrors`; `SelectIssueCommand` selects the node on the canvas. Each code has a string
  `flows.issue.{code}` with `{0}` = node name where a node is involved.
- Strings (EN and FR): the labels of every field (`flows.inspector.*`), `flows.source.*` (Status/Statut, Header/En-tête, Body/Corps,
  Variable/Variable, Text/Texte), `flows.operator.*` (equals/égal à, not equals/différent de, contains/contient, does not contain/ne
  contient pas, matches regex/correspond à l'expression, exists/existe, is missing/est absent, greater than/supérieur à, less
  than/inférieur à), `flows.match.all` "All checks"/"Toutes les conditions", `flows.match.any` "Any check"/"Au moins une condition",
  `flows.severalLinks` "{0} links: edit them on the canvas"/"{0} liens : modifiez-les sur le canevas", `flows.maxItemsRange` "Between 1
  and 10000"/"Entre 1 et 10000", `flows.delayRange` "Between 0 and 60000 ms"/"Entre 0 et 60000 ms", and one `flows.issue.*` per code
  (for example `flows.issue.noStart` "The flow has no start node."/"Le flux n'a pas de nœud de début.", `flows.issue.unreachable` "'{0}'
  is never reached from the start."/"« {0} » n'est jamais atteint depuis le début.", `flows.issue.requestNotFound` "'{0}': the request no
  longer exists."/"« {0} » : la requête n'existe plus."; write the others in the same style).

## Out of scope

The list, saving and running (M9-17, M9-18), views.

## Acceptance criteria

- [ ] Tests in `Yaapic.ViewModels.Tests/Flows/`: mode follows the selection; editing the flow name, a variable, a node name and each
  kind's settings updates `canvas.Definition`; typing three characters in one field is one undo step; out-of-range `MaxItems` and
  `DelayMs` are not applied; request search filters and selecting a choice sets `RequestId`; `OpenRequestCommand` raises its event;
  check rows enable/disable name and value; `Links` show the targets and `SelectedTarget` calls `SetLink`; read-only refuses edits;
  issues list an error and a missing-request warning, and `SelectIssueCommand` selects the node.
- [ ] Localization tests green; architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(viewmodels): add the flow inspector`
