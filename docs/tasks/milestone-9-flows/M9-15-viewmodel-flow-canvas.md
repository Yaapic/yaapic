# M9-15: ViewModel: flow canvas interaction

Status: todo
Platform: any
Depends on: M9-05, M9-13

## Goal

The canvas view model: nodes and edges ready to render, the viewport, and every pointer and keyboard interaction of ADR 0031 ("Editor
interaction"), so the WinUI and Avalonia canvases only draw and forward events.

## Design decisions

- Read first: ADR 0031; M9-13 (geometry, hit testing, viewport); `src/Yaapic.ViewModels/Mocks/MockServersViewModel.cs` (editing an
  immutable definition, `IsEquivalentTo`), the CommunityToolkit.Mvvm style of the project (`[ObservableProperty]`, `[RelayCommand]`).
- `src/Yaapic.ViewModels/Flows/` (namespace `Yaapic.ViewModels.Flows`):
  - Input enums: `FlowPointerButton` (`Left`, `Middle`, `Right`), `FlowModifiers` (`[Flags]`: `None`, `Shift`, `Control`), `FlowKey`
    (`Delete`, `Left`, `Right`, `Up`, `Down`, `Tab`, `Z`, `Y`).
  - `FlowNodeRunState` enum: `None`, `Running`, `Passed`, `Failed`, `Error`, `Skipped`.
  - `FlowPortViewModel`: `Name`, `Label` (empty for a lone `out`), `X`, `Y` (relative to the node), `IsOutput`.
  - `FlowNodeViewModel` (observable): `Id`, `Kind`, `Title`, `Summary`, `X`, `Y`, `Width`, `Height`, `Ports`, `IsSelected`, `RunState`,
    `RunCount`, `RunCountText` ("×{n}" when more than 1, else empty), `HasWarning`, `WarningText`, `AccessibleName` ("{kind}: {name}").
    `Summary` per kind: request "{METHOD} {request name}" or `flows.missingRequest`; script "JavaScript"/"Lua"; condition and assert the
    first enabled check label plus " (+{n})" when more; forEach "{source} {name}"; delay "{n} ms"; setVariable the first variable plus
    " (+{n})"; start and end empty. Request names come from an `IFlowRequestResolver` passed to the canvas (`SetRequests` replaces it and
    refreshes summaries and warnings).
  - `FlowEdgeViewModel` (observable): `Id`, `From`, `Port`, `To`, `Curve` (`FlowBezier`, canvas units), `IsSelected`, `IsTaken`,
    `AccessibleName` ("{from name} {port} to {to name}").
  - `FlowCanvasViewModel`:
    - `FlowDefinition Definition` (read-only property), `event EventHandler? DefinitionChanged` (raised after every change, undoable or
      not); `void Load(FlowDefinition flow)` (rebuilds nodes and edges, clears selection and undo, viewport `Fit` when the size is known);
      `void Apply(FlowDefinition flow, string? coalesceKey = null)` (an edit from outside, e.g. the inspector; pushes one undo snapshot,
      except when `coalesceKey` equals the previous call's key, so typing in one field is one undo step).
    - `ObservableCollection<FlowNodeViewModel> Nodes`, `ObservableCollection<FlowEdgeViewModel> Edges` (updated in place: a moved node
      changes `X`/`Y` and its edges' `Curve`, it is not recreated).
    - Viewport: `Zoom`, `OffsetX`, `OffsetY`, `ZoomText` ("{n} %"), `void SetViewportSize(double width, double height)`;
      `PendingEdge` (`FlowBezier?`, the dashed connection being drawn, canvas units).
    - Pointer (screen pixels): `PointerPressed(double x, double y, FlowPointerButton b, FlowModifiers m)`, `PointerMoved(double x,
      double y)`, `PointerReleased(double x, double y)`, `PointerWheel(double delta, double x, double y)`; a state machine `Idle`,
      `Panning`, `DraggingNodes`, `Connecting`. Press on an output port -> `Connecting`; release on a node accepting the edge
      (`FlowValidator.CanConnect`) adds it (one undo step), otherwise nothing. Press on a node -> select (Ctrl/Shift toggles) and
      `DraggingNodes` (positions follow the pointer; on release each moved node snaps to the grid; one undo step when something moved).
      Press on an edge -> select it. Press on the background (left) or with the middle button anywhere -> `Panning`; a background press
      and release that moved less than 3 px clears the selection. Right button: ignored (no context menu in this milestone).
    - `bool KeyDown(FlowKey key, FlowModifiers m)` (returns handled): Delete removes selected nodes (never `start`) with their edges
      and the selected edge; arrows move selected nodes by one grid step; Ctrl+Z / Ctrl+Y; Tab / Shift+Tab select the next / previous
      node in list order (wraps).
    - Selection: `FlowNodeViewModel? SelectedNode` (the single selected node, else null), `FlowEdgeViewModel? SelectedEdge`,
      `IReadOnlyList<Guid> SelectedNodeIds`, `event EventHandler? SelectionChanged`; `void Select(Guid nodeId)` (also brings it into
      view when off screen).
    - Commands: `AddNodeCommand` (`FlowNodeKind` parameter; every kind but `Start`; placed at the viewport centre snapped, moved one grid
      step right and down while a node has the same position; named by the kind's default name `flows.kind.*`; selected),
      `DeleteSelectionCommand`, `UndoCommand`, `RedoCommand` (snapshots of `Definition`, 50 levels, a new edit clears redo),
      `FitCommand`, `ResetZoomCommand`, `ZoomInCommand`, `ZoomOutCommand` (factor 1.2 about the centre).
    - `void SetLink(Guid from, string port, Guid? to)`: replaces every edge of that port by one edge to `to` (none when null); one undo
      step; used by the inspector's "Next node" pickers.
    - Run display: `void ResetRunState()`, `void MarkRunning(Guid nodeId)`, `void MarkStep(FlowStepResult step)` (state from the outcome,
      `RunCount + 1`, edges of `step.Port` from that node `IsTaken = true`).
    - `IsReadOnly` (bool): while a run is going, edits (drag, connect, delete, add, undo, inspector) are refused; pan, zoom and selection
      still work.
- Strings (EN and FR, keys `flows.kind.start` .. `flows.kind.assert`: "Start"/"Début", "End"/"Fin", "Request"/"Requête",
  "Script"/"Script", "Condition"/"Condition", "For each"/"Pour chaque", "Delay"/"Délai", "Set variable"/"Définir une variable",
  "Assert"/"Vérification"; `flows.missingRequest` "Missing request"/"Requête introuvable"; port labels `flows.port.*`: "error"/"erreur",
  "true"/"vrai", "false"/"faux", "item"/"élément", "done"/"terminé", "pass"/"réussi", "fail"/"échec").

## Out of scope

The inspector (M9-16), the list and saving (M9-17), running (M9-18), views.

## Acceptance criteria

- [ ] Tests in `Yaapic.ViewModels.Tests/Flows/FlowCanvasViewModelTests.cs` driving the pointer API in screen pixels at zoom 1 and 2:
  connect from a port to a node (edge added, `DefinitionChanged`), refused onto `start` and as a duplicate; drag a node (live position,
  snapped on release, edges' curves updated, one undo step); click selects, Ctrl+click toggles, background click clears; pan changes the
  offset; wheel zoom keeps the point under the pointer; Delete keeps `start` and removes edges of deleted nodes; arrows move by 20;
  undo/redo across add, move, connect, delete; `Apply` with the same coalesce key twice is one undo step; Tab wraps; `AddNode` placement
  avoids an occupied position; `SetLink` replaces edges; summaries per kind and the missing-request warning; `MarkStep` sets state,
  count and taken edges; read-only mode refuses edits but pans.
- [ ] Localization tests green; architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(viewmodels): add the flow canvas view model`
