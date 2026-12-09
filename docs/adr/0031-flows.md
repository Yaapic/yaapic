# ADR 0031: Flows: model, file format and canvas editor

Status: Accepted

See also: [ADR 0032](0032-flow-execution.md) (how a flow runs, results, reports, command line), [ADR 0018](0018-collection-runner.md),
[ADR 0009](0009-scripting.md), [ADR 0005](0005-storage-format.md), [ADR 0008](0008-collections-globals-history-storage.md),
[ADR 0020](0020-mock-servers.md), [ADR 0023](0023-automation-views-in-main-window.md), [ADR 0028](0028-mock-route-conditions.md). The
Flows cards of milestone 9 (M9-01 to M9-26) implement this ADR and ADR 0032; they are their reference.

## Context

Milestone 9 adds flows: a visual workflow of saved requests and small logic blocks drawn as a graph (nodes joined by edges), in the
spirit of Postman Flows. A flow chains requests, branches on responses, loops over JSON arrays, waits, sets variables and asserts,
without writing a script for each step. Yaapic already has everything a flow needs to *send* (`RunStepExecutor`,
`ScriptedRequestSender`, `RunVariableState`, the variable scopes, the script engines); what is new is the graph model, its file, the
editor (a pan/zoom canvas on two UI toolkits) and the graph traversal (ADR 0032).

## Options considered

1. **What a flow node references.**
   - *A saved request by id (chosen).* One source of truth: editing the request in its tab changes every flow that uses it;
     authentication, scripts of the request and its folders, certificates and settings apply unchanged.
   - An inline copy of the request inside the flow file. Rejected: duplicates the request editor, drifts from the collection.
2. **Where flows are stored.**
   - *Workspace files `flows/<slug>.flow.yaml` (chosen).* Shared through Git like requests, mock servers and monitors (ADR 0020, 0021).
   - Per-user `.yaapic/` state. Rejected: a flow is team content.
   - Inside a collection folder. Rejected: a flow may use requests of several collections.
3. **Node shape in the file.**
   - *One flat node record with a `kind` and one optional section per kind (chosen),* the pattern of protocol requests (ADR 0024).
     VYaml generated DTOs, no polymorphic deserialisation, no reflection.
   - A polymorphic YAML tag per kind. Rejected: VYaml union support needs a type discriminator registry and makes unknown kinds an
     error instead of a skip.
4. **Where the canvas logic lives.**
   - *Geometry and hit testing in Core, interaction state in ViewModels, rendering only in the two App projects (chosen).* One tested
     implementation; WinUI and Avalonia stay thin and look the same.
   - A canvas control per toolkit with its own logic. Rejected: two implementations to test by hand and keep in sync.
   - A graph-editor package. Rejected: none covers both WinUI 3 and Avalonia, and the Avalonia ones use reflection-based bindings.
5. **Rendering.**
   - *Built-in panels and shapes: nodes as templated items on a `Canvas`, edges and the grid drawn by a small custom layer (chosen).*
   - Win2D (WinUI) or direct SkiaSharp (Avalonia). Rejected: a new package per toolkit for a graph of at most 500 nodes.

## Native AOT risks

- File format: VYaml source-generated `[YamlObject]` DTOs, as every other workspace file. No reflection.
- Canvas: framework controls only (`Canvas`, `ItemsControl`/`ItemsRepeater`, `Path`, `PathGeometry`, `BezierSegment` on WinUI; `Canvas`,
  `ItemsControl` and a `Control.Render` override on Avalonia). No package.
- WinUI 3 does not evaluate `{Binding}` in a `Setter` of an item container style, so node positions cannot be bound through
  `Canvas.Left`/`Canvas.Top` setters; the WinUI canvas positions node containers from code-behind on `PropertyChanged`. The spike
  M9-03 ([`docs/spikes/m9-flows.md`](../spikes/m9-flows.md)) confirmed the approach on both toolkits (300 nodes, 400 edges, pan and
  zoom, AOT publish with 0 IL2xxx/IL3xxx warnings, no trimming root) with two adjustments: on WinUI the viewport is a composition
  `TransformMatrix` on the content visual, not a XAML `RenderTransform` (whose scale changes re-rasterise every node, 4 fps while
  zooming), and on Avalonia the edges are drawn in a few batched geometries, not one `DrawGeometry` per edge (10 fps with 400 edges).
  On WinUI an `ItemsPanelTemplate` read from resources in C# fails its cast under AOT; panels are set in XAML.

## Decision

### Model (`Yaapic.Domain.Flows`)

- `FlowDefinition`: `Id` (GUID), `Name`, `Variables` (initial flow variables, `KeyValueEntry` list), `Nodes`, `Edges`.
- `FlowNode`: `Id`, `Kind`, `Name`, `X`, `Y` (top-left corner in canvas units, dip at zoom 1), plus the settings of its kind:

  | Kind (`kind:`) | Settings | Output ports |
  |---|---|---|
  | `start` | none | `out` |
  | `end` | none | none |
  | `request` | `request`: id of a saved request | `out`, `error` |
  | `script` | `script`: language (`javascript` or `lua`) and source | `out`, `error` |
  | `condition` | `match` (`all` or `any`), `checks` | `true`, `false` |
  | `forEach` | `forEach`: `source`, `name`, `itemVariable`, `maxItems` | `item`, `done` |
  | `delay` | `delayMs` (0 to 60 000) | `out` |
  | `setVariable` | `assignments`: `variable`, `source`, `name` | `out` |
  | `assert` | `checks` | `pass`, `fail` |

  Every kind except `start` has one input port (`in`). The ports of a kind are fixed (`FlowPorts.OutputsOf(kind)`).
- `FlowEdge`: `Id`, `From` (node id), `Port` (an output port of that node), `To` (node id). An edge carries the **payload** the source
  node emitted on that port to the target node (ADR 0032, "Payload").
- **Value sources** (`checks`, `assignments`, `forEach`): `status` (status code of the payload response), `header` (`name` = header,
  case-insensitive), `body` (`name` = a JSON path in the [ADR 0028](0028-mock-route-conditions.md) syntax, `user.id` or
  `$.items[0].sku`; empty = the whole body), `variable` (`name` = a variable resolved through every layer, flow variables first),
  `text` (`name` = a template whose `{{variables}}` are resolved).
- **Checks** (condition and assert): `source`, `name`, `operator`, `value` (a template, resolved before comparing), `enabled`, `label`
  (assert only: the test name; empty = generated "{source} {name} {operator} {value}"). Operators: the seven of ADR 0028 (`equals`,
  `notEquals`, `contains`, `notContains`, `regex`, `exists`, `missing`) plus `greaterThan` and `lessThan` (both sides parsed as invariant
  numbers; a side that does not parse never matches). Regex options and timeout are those of mock conditions.
- **Validation** (`FlowValidator`, Domain, pure): errors block a run, warnings do not.
  - Errors: no `start` node or more than one; an edge whose `From` or `To` is unknown, whose `Port` is not an output of its source kind,
    or whose target is the `start` node; a duplicate edge (same `From`, `Port`, `To`); a `request` node without a request id; a
    `script` node with an empty source; a `forEach` node with `maxItems` outside 1 to 10 000 or an empty `itemVariable`; a `delay`
    outside 0 to 60 000 ms; an unknown `source` or `operator` in an enabled check or assignment; an empty `variable` in an assignment;
    more than 500 nodes or 1 000 edges.
  - Warnings: a node not reachable from `start`; a `request` node whose request no longer exists (checked by the view model and the
    command line against the tree, not by the Domain validator); an `error` or `fail` port without an edge.
  - Cycles are allowed (retry loops); ADR 0032 bounds them.

### File format

`flows/<slug>.flow.yaml`, `version: 1`, the rules of `docs/file-format.md` (UTF-8 without BOM, `\n`, keys in the order shown, unknown
keys ignored, a missing or different `version` is an error, multi-line scripts as literal blocks). Slugs fall back to `flow`. Per-kind
keys are written only for their kind and read back as defaults for the others; a node with an unknown `kind` is skipped and reported as
a listing warning (a newer Yaapic may add kinds). No secrets in flow files: variables are plain text, like environment values that are
not secret.

```yaml
version: 1
id: 11111111-1111-1111-1111-111111111111
name: Checkout
variables:
- key: user
  value: alice
  enabled: true
nodes:
- id: 22222222-2222-2222-2222-222222222222
  kind: start
  name: Start
  x: 40
  y: 120
- id: 33333333-3333-3333-3333-333333333333
  kind: request
  name: Login
  x: 300
  y: 120
  request: 44444444-4444-4444-4444-444444444444
- id: 55555555-5555-5555-5555-555555555555
  kind: condition
  name: Logged in?
  x: 560
  y: 120
  match: all
  checks:
  - source: status
    name: ''
    operator: lessThan
    value: '400'
    enabled: true
    label: ''
edges:
- id: 66666666-6666-6666-6666-666666666666
  from: 22222222-2222-2222-2222-222222222222
  port: out
  to: 33333333-3333-3333-3333-333333333333
- id: 77777777-7777-7777-7777-777777777777
  from: 33333333-3333-3333-3333-333333333333
  port: out
  to: 55555555-5555-5555-5555-555555555555
```

Other per-kind keys: `script:` (`language`, `source`), `forEach:` (`source`, `name`, `itemVariable` default `item`, `maxItems` default
1 000), `delayMs:`, `assignments:` (list of `variable`, `source`, `name`). A new flow is created with one `start` node at (40, 120).

### Canvas geometry (`Yaapic.Core.Flows.FlowGeometry`, pure)

- Units are dip at zoom 1. Grid 20; a dropped or added node snaps its top-left corner to the grid.
- Node size: width 200, height `40 + 24 × max(1, output port count)`. Header: name (first line) and a muted summary (second line:
  request method and name, "status lessThan 400", "500 ms", ...). Input port at (0, 20). Output port `i` at (200, 52 + 24 × i), its
  name written left of it (nodes with one `out` port show no name).
- Edge: cubic Bézier from the output port `p0` to the input port `p3`, control points `p0 + (d, 0)` and `p3 − (d, 0)` with
  `d = max(40, |p3.x − p0.x| / 2)`; a backward edge (`p3.x < p0.x + 80`) uses `d = clamp(|p3.y − p0.y| / 4, 40, 100)` so it
  loops back close to its nodes.
- Hit testing in canvas units, tolerances in screen pixels divided by the zoom: port radius 8, edge distance 6 (the curve sampled in 24
  segments). Priority: port, then node (topmost = last in the list), then edge, then background.
- Viewport: zoom 0.25 to 2.0, offset in screen pixels; `screen = canvas × zoom + offset`. Mouse wheel: factor 1.1 per notch (delta 120),
  about the pointer. "Fit": the node and edge bounds (control-point boxes) plus a 40 margin fit the viewport, zoom at most 1. "100 %" resets the zoom about the centre.

### Editor interaction (`Yaapic.ViewModels.Flows`)

- The views forward pointer and key events in screen coordinates; the canvas view model decides. Press on a port of an output: start
  a connection (a dashed pending edge follows the pointer); release on a node with an input port: add the edge (refused silently when
  the validator would reject it). Press on a node: select it (Ctrl or Shift toggles it in the selection) and drag every selected node.
  Press on an edge: select it. Press on the background with the left button, or anywhere with the middle button: pan; a click on the
  background without moving clears the selection. Rectangle selection was out of scope here; see the F-18 amendment below.
- Keyboard: Delete removes the selected nodes (never `start`) with their edges, and the selected edges; arrow keys move the selected
  nodes by one grid step; Ctrl+Z / Ctrl+Y undo and redo (snapshots of the definition, 50 levels); Tab and Shift+Tab select the next or
  previous node in list order. Every edge can also be made without a pointer: the inspector lists each output port of the selected node
  with a "Next node" picker.
- Nodes are added from an "Add node" menu (every kind but `start`) at the centre of the viewport, moved down one grid step at a time while
  the place (grown by one grid step on each side) overlaps a node, at most 100 steps; the new node is selected.
- Shortcuts (amendment, flows UX audit F-05): the section handles Ctrl+S (save), F5 or Ctrl+Enter (run) and Shift+F5 (stop) wherever the
  focus is inside the Flows section, as a bubbling key handler, so a text box or the canvas that consumes a key itself keeps it; the main
  window's Ctrl+S routes to the flow save while the Flows section is shown (the Requests section keeps saving the active tab). The canvas
  handles, only while it has the focus so text editing is never hijacked: Ctrl+A (select every node), F2 (focus the name box of the
  selected node, with exactly one selected), Ctrl+0 (fit to view), Ctrl+= and Ctrl+- (zoom in and out; the numpad keys too). The decisions
  live in `FlowsViewModel.HandleShortcut` and `FlowCanvasViewModel.KeyDown`; the views only map keys. The key is part of every tooltip
  ("Save (Ctrl+S)", "Run (F5 or Ctrl+Enter)", ...). This replaces "Ctrl+S keeps doing nothing outside the requests section" for Flows.
- Context menu (amendment, F-07): right click, the Menu key or Shift+F10 opens a menu at the pointer, or on the selected node (the view
  centre without selection) from the keyboard. On a node (a right click on an unselected node selects it first, a selected one keeps a
  multiple selection): Rename (F2), Duplicate (copies without edges, never `start`), Delete, and Open request or Open flow when the node
  calls one. On an edge: Delete. On the background: "Add node here" (a submenu by kind, the node lands under the pointer, unconnected,
  same overlap rule as above) and Fit. The entries are built by `FlowsViewModel.BuildContextMenu` as `FlowMenuItem` data; each view
  draws them with its native menu. "Select in results" already happens when a node is selected.
- Copy, cut and paste (amendment, F-09): Ctrl+C, Ctrl+X and Ctrl+V on the canvas (also Cut, Copy and Paste in the context menus). The selected nodes and the edges between them go to an in-memory canvas clipboard (never `start`; it lives with the canvas, so it works across flows of the app, not across apps). Paste creates new ids, offset by two more grid steps per paste, or with its top-left corner at the pointer from the background menu; one undo step, pasted nodes selected. Cut is copy then delete.
- Connection dropped on empty canvas (amendment, F-08): releasing a pending edge on the background opens a menu of node kinds at the pointer (`FlowsViewModel.BuildDropMenu`); the chosen node is created there, snapped, connected from the dragged port, as one undo step. Releasing on a node the edge cannot reach writes a warning to the console.
- Rectangle selection (amendment, F-18): Shift or Ctrl with a left press on the background draws a selection rectangle (screen-space
  overlay, `FlowCanvasViewModel.Marquee`); every node it touches is added to the selection held at the press, live while dragging. A plain
  drag on the background keeps panning; a modified click without a drag leaves the selection as it was.
- Connect feedback and edge re-targeting (amendment, F-17): while a connection is dragged, every node `FlowValidator.CanConnect` accepts
  is outlined like a selected node and every other one is dimmed (`FlowNodeViewModel.ConnectHint`; the source node is left as is). A press
  within the port radius of the target end of the selected edge grabs that end: the edge itself follows the pointer, and releasing on
  another node it can reach moves the edge there (same id, one undo step); releasing on empty canvas or on its own target leaves it
  unchanged, on a node it cannot reach logs the rejection. Hovering the lone `out` port of `start`, `delay` and `setVariable` (drawn
  without a label) shows the port label next to it (`FlowCanvasViewModel.PortHint`); the views forward pointer moves without a press for
  this.
- Align and tidy (amendment, F-20): `Yaapic.Core.Flows.Canvas.FlowLayout` is pure geometry. `Arrange` aligns the selection left or top
  (two nodes or more) or distributes it horizontally or vertically with equal gaps between node edges, the two extreme nodes fixed (three
  nodes or more). `Tidy` lays the whole flow out in columns: `start`, then nodes without an incoming edge, in the first column; every
  other node one column after the furthest node leading to it (longest path), edges back to a node on the current depth-first path (loops)
  ignored; a column lists its nodes top down in depth-first order, output ports in display order; columns are 80 apart, rows 40; `start`
  stays where it is. Every position is snapped to the grid and each action is one undo step; Tidy then fits the view. They are reached
  from an "Arrange" toolbar button (Align left, Align top, Distribute horizontally, Distribute vertically, Tidy layout), an "Arrange"
  submenu of the node context menu when several nodes are selected, and "Tidy layout" in the background context menu.
- Accessible name of a node: "{kind}: {name}"; of an edge: "{from} {port} to {to}". The Avalonia edge layer draws the curves itself, so
  an invisible mirror list gives each edge an automation element with that name and its run status as item status (amendment, F-16;
  WinUI names each edge path).

### Main window section

- `ShellSection.Flows`: a rail entry between Runner and Load test (icon `YiFlow`, a new icon of the kit, tooltip and accessible name
  `flows.title` "Flows" / "Flux"), shown as ADR 0023 describes (sidebar and request area hidden, state kept while another section is
  shown). Palette entries: "Flows" (shows the section) and "New flow" (shows the section and creates a flow).
- Flow list, guidance and sub-flow navigation (amendment, flows UX audit F-13, F-14, F-15, F-19): the list has a search box (`FlowSearch`, a
  case-insensitive part of the name, applied to `FilteredFlows` with the fewest changes so the selection survives), a context menu
  (`BuildFlowListMenu`: New, Rename, Duplicate, Delete; the flow under the pointer is selected first), F2 or a double click to rename
  (`RenameCommand`: a text prompt; an unedited flow is saved at once, a dirty one keeps the rename with its edits) and a glyph with text
  for the last run of the session (`FlowListItemViewModel.LastRun`: passed, failed or any failed step, canceled; kept in memory only).
  A flow with only Start shows a guidance card on the canvas (`ShowEmptyGuidance`) with an Add request button. A double click on a
  sub-flow node opens the called flow, on a request node its saved request (`FlowCanvasViewModel.Activate`, `NodeActivated`); the flows
  opened this way form a trail (`Breadcrumb` "Parent > Child", `BackCommand`, Alt+Left, which the canvas leaves alone because arrows with
  Alt no longer move nodes). The same unsaved-edits question as any switch applies and a refusal leaves the trail unchanged; choosing a
  flow in the list clears the trail. The toolbar groups Run with its options menu (Keep variable values moved there) and the issue pill,
  Save, edit tools (undo, redo, add node) and view tools (fit, zoom), with icons of the app's glyph set.
- Layout: the flow list on the left (180 dip: search, New, Duplicate, Delete), the toolbar and canvas in the centre, the inspector on the right
  (260 dip: the selected node's name and settings, or the flow name and initial variables when nothing is selected), the run results
  below the canvas (a splitter, collapsed until the first run).
- Request picker in the inspector: every saved request as "Collection/Folder/Request" with a search box; a missing request shows
  "Missing request" in the node summary with the warning colour.
- Reusing flow variables (amendment, Set variable feedback): `FlowVariableNames.Normalize` trims a typed name and drops the braces of a
  `{{name}}` reference, both where a variable is written (assignments, loop item, sub-flow outputs, script locals) and where the
  `variable` source reads one, so ` token ` or `{{token}}` in a name box means `token`; names stay case-sensitive. The variable source's
  name box gets the same colouring and `{{` suggestions as a text box. `FlowVariableScope` (ViewModels) lists what a node can reference:
  loop variables, inputs, initial variables, then upstream set-variable targets, sub-flow outputs and the literal names of
  `yaapic.variables.set("name", ...)` calls in upstream script nodes and in the request scripts of upstream request nodes
  (`ScriptVariableNames.FindSets`, a text scan: computed names are missed; folder and collection scripts are not scanned), then the other
  variables of the newest kept run (F-22 history) flagged "seen in the last run". `FlowVariableScope.NotBefore` names the variables the
  flow sets only in nodes that do not run before the node; an unresolved `{{name}}` popup says which node sets it later or on another
  branch, and otherwise that no block before sets it. A request opened from a flow node (inspector, step, double click) gets the flow
  layer of the first node of the open flow that sends it, until it is opened from another node. The script editor of a script node
  suggests the node's variables inside `yaapic.variables.get("` and the other scope calls. The set-variable form explains how to reuse
  a value and each assignment has a button that copies its `{{name}}` reference.
- Saving: a Save button and a dirty marker, as mock servers: switching flows or closing Yaapic with unsaved edits asks Save / Discard /
  Cancel (`ConfirmUnsavedAsync`). Ctrl+S saves the flow while the section is shown (see Shortcuts below; ADR 0023 for the requests section).
- Run state on the canvas: each node shows a badge of its last outcome in the current run (running, passed, failed, error, skipped, or
  not reached once the run ended without visiting it) and how many times it ran when more than once. Edges are active (being travelled,
  dash march), taken, taken after a failure, or not taken. The canvas view model decides every state; the views only draw them. With the
  operating system's reduced-motion setting there is no pulse, dash march or fade, only the colours. Colour is never the only cue: each
  state has a badge glyph and a text exposed as the automation status.

### Export and import (amendment)

- **Format.** A `.flows.yaml` file is a YAML stream: a header document `format: yaapic-flows`, `version: 1`, `requests:` (list of `id` and
  `path`, "Collection/Folder/Request" in the exporting workspace), then one document per flow, byte for byte the `flows/*.flow.yaml`
  format (its own `version: 1`). Reusing the workspace format keeps one serializer and makes a copied `.flow.yaml` importable as is (a
  single document without the header is read as one flow). The header version is checked first: higher is "exported by a newer Yaapic,
  update", lower or a broken flow document is an error naming it. `IFlowBundleFormat` (Core) is implemented by
  `FlowBundleSerializer` (Infrastructure); it splits documents on `---` lines at column 0, which cannot be scalar content.
- **References.** Sub-flows are embedded: exporting a flow adds every flow it calls, transitively, once (`FlowTransfer.Export`).
  Requests are exported by stable reference only, as decided above for the model (one source of truth; embedding would fork the
  collection). On import (`FlowTransfer.Plan`, Core, pure) a request id missing from the workspace is re-mapped when exactly one
  request has the recorded path, otherwise kept and reported (the node shows "Missing request"); a called flow neither in the file nor
  in the workspace is reported (the node shows "Missing flow"). Nothing is dropped silently.
- **Collisions.** A flow collides when its id, or its name ignoring case, is in the workspace. The user picks once for all of them
  (`IDialogService.ChooseAsync`): Rename (default: next free "Name N", a new id when the id is taken), Replace (the existing id is kept so
  its callers still call it) or Skip (callers in the file are pointed to the existing flow). Sub-flow ids are re-mapped consistently.
- **Secrets.** Flow files hold no secrets (variables are plain text on disk); the export still blanks any variable flagged secret.
  Vault values never reach a flow, only `{{name}}` references.
- **Limits.** The file goes through `IImportInputReader` (50 MiB), at most 1 000 flows per file, a flow over 500 nodes or 1 000 edges is
  refused, a duplicate id in the file is ignored, and each imported flow is checked with `FlowValidator` (errors are reported, the flow
  is still saved to be fixed in the editor, as an edited flow is). Names from the file never become paths: the store slugifies them.
- **UI.** An "Import / export" button under the flow list and the end of the list's context menu (`BuildTransferMenu`): Import flows…,
  Export flow… (the open flow as edited), Export all flows…; the result (imported names, then one line per remark) is shown in a dialog
  and written to the console.
- **Command line.** `yaapic-cli flow` runs workspace flows only; an exported file must be imported (or its documents copied into
  `flows/`) first. A CLI import/export command is deferred.

### Out of scope

Importing Postman Flows (undocumented format); parallel branches; inline requests (sub-flows, a flow node calling
another flow, were added by [ADR 0037](0037-sub-flows.md)); grouping, comments on the canvas, a minimap, a continuous auto-layout (rectangle selection and a one-shot Tidy came with the F-18 and
F-20 amendments); plugin-defined
node kinds (ADR 0033 may add them later); detaching the Flows view into its own window (ADR 0029); flows in monitors and load tests
(ADR 0032).
