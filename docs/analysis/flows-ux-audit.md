# Flows: functional and UX/UI audit

Scope: the Flows section as shipped by milestone 9 (ADR 0031, 0032, 0037; cards M9-01 to M9-112), in the view model layer
(`src/Yaapic.ViewModels/Flows`), Core (`src/Yaapic.Core/Flows`), and both front-ends (`src/Yaapic.App.Avalonia/Views/Flow*`,
`src/Yaapic.App.WinUI/Views/Flow*`). Read-only audit: nothing in the code was changed.

Two improvements are already decided and are **not** proposed again here: (A) a resizable right panel (inspector), and (B) assisted
variable input in block configs. Where a proposal below depends on or feeds one of them, the interaction is noted.

## 1. Current state

### Layout

- A fixed three-column grid: flow list `180`, canvas `*` (min 360), inspector `220`. ADR 0031 says the inspector is 260 dip; both
  front-ends use 220. On a 1366 px laptop with the app's rail, the canvas gets about 900 px, and the inspector forms (check cards with
  four fields, sub-flow mapping rows with `Auto,*,*,Auto` columns) are cramped. Decided item A addresses the width.
- The centre column stacks a two-row toolbar (Run/Stop, Save, dirty dot, "Keep variable values"; then undo, redo, "Add node" menu,
  fit, zoom -, zoom %, zoom +, 100 %), the canvas, and a results panel that appears from the first step of a run, behind a splitter,
  collapsible, sized by the code-behind.
- The flow list only has New, Duplicate and Delete buttons, plus an empty state ("No flow yet" + New). No search, no rename in place
  (the name is edited in the inspector when nothing is selected), no context menu, no last-run status.

### Inspector

- Three modes driven by the canvas selection: flow (name, initial variables, sub-flow interface inputs and outputs, **validation
  issues**), node (name, kind, per-kind form, "Next nodes" pickers per output port, Delete), edge (text and Delete).
- Per-kind forms: request (`AutoCompleteBox` / `AutoSuggestBox` search over every saved request, "Open request"); sub-flow (flow search,
  "Open flow", input mappings with a source combo and a free text value, output mappings to a variable name, stale-row markers);
  script (language segments + the code editor with script completion); condition (match all/any); condition and assert (check cards:
  enabled, source combo, "Name", operator combo, value, label for asserts); for-each (source, name, item variable, max items); delay
  (ms); set variable (assignments: variable, source, name).
- Every value field is a plain `TextBox`. The meaning of the "Name" field changes with the source (`status`: unused, `header`: header
  name, `body`: JSON path, `variable`: variable name, `text`: a `{{template}}`), but its label and placeholder stay "Name". The user
  must know the payload model (ADR 0032: checks read the payload that arrived on the edge, that is the last response) and type JSON paths
  and variable names from memory. Decided item B addresses the typing; the labels and the payload model are not covered by it.
- Combos are value based and synced in code-behind (enums cannot cross XAML under Native AOT), which is why each front-end has a fair
  amount of `Loaded`/`SelectionChanged` plumbing per row type.

### Canvas

- `FlowCanvasViewModel` owns every interaction (ADR 0031): pan with left drag on background or middle drag anywhere, wheel zoom about
  the pointer (0.25 to 2.0), Fit / 100 % / zoom buttons, select by click, Ctrl/Shift toggles, drag the selection, snap to a 20 grid on
  release, connect by dragging from an output port onto a node, select an edge by click, Delete, arrows move by a grid step, Ctrl+Z /
  Ctrl+Y (50 snapshot levels, inspector typing coalesced per field), Tab / Shift+Tab cycle nodes, `Reveal` zooms to 1 when below 75 %.
- New nodes come only from the "Add node" menu and land at the viewport centre, pushed down until free. The right button is ignored
  (`PointerPressed` returns early), so there is no context menu. A connection dropped on the background or on an invalid target is
  dropped silently. There is no copy/paste, rectangle selection, select all, minimap, alignment or auto-layout (all listed as out of
  scope in ADR 0031).
- Nodes show kind glyph, title, summary, a warning triangle only for a missing request or missing called flow, run badge and run count.
  Validator issues (empty script, unreachable node, open error port, bad for-each range, ...) are **not** marked on the node.

### Run experience

- Run is disabled while the flow has validation errors; the reason is only visible in the flow-mode inspector (nothing selected). With a
  node selected, the user sees a grey Run button and no explanation.
- During a run the canvas is read-only, nodes and edges animate (reduced motion honoured; on Avalonia only through the
  `YAAPIC_REDUCE_MOTION` environment variable), the results panel lists steps in index order with nesting for sub-flows, a filter
  All / Failed, JSON and JUnit export. Selecting a step reveals its top-level node on the canvas.
- Step details: error, tests, console lines, and for request steps only the status code in the row. The response itself (body, headers)
  is not kept: `FlowStepResult.Request` is a `RunRequestResult` (method, URL, status, size, tests, console, error), and `FlowPayload` is
  not stored per step. The final flow variables are kept as **names only** (`FlowRunResult.VariableNames`, by design for reports).
- There is no way to re-run one step, run from a node, re-run only failed branches, or keep earlier runs. Debugging is listed as out of
  scope in ADR 0032.
- The reverse link (canvas node to its step rows) does not exist: clicking a node after a run does not show its outcome or error.

### Sub-flows

- Sub-flow node with a flow picker, input/output mapping tables, stale rows, nested step rows in results, cycle and depth validation.
  "Open flow" switches the whole section to the called flow (asking about unsaved edits); there is no way back other than the list.

### Keyboard and accessibility

- Accessible names on toolbar buttons, nodes ("{kind}: {name}"), run status as `ItemStatus`, `LiveSetting=Polite` on the status line,
  inspector fields named.
- Keyboard gaps: Ctrl+S does nothing in Flows (ADR 0031 kept the ADR 0023 rule), no Run shortcut, no Ctrl+A, no copy/paste, no shortcut
  hints in tooltips. Toolbar icons are Unicode characters (`↶ ↷ ⤢ − +`) while the rest of the app uses the `YaapicGlyph*` icon kit.
- **Avalonia keyboard trap**: `FlowCanvas` maps `Key.Tab` to node cycling and handles it whenever the flow has nodes, and there is no
  Escape exit. WinUI has `OnCanvasKeyDown` (Escape moves focus to the next/previous element); Avalonia has none, so keyboard users cannot
  leave the canvas (WCAG 2.1.2).
- **Avalonia edges are not exposed to UI Automation**: `FlowEdgeLayer` draws the curves itself and never uses
  `FlowEdgeViewModel.AccessibleName`; WinUI sets the name and run status on each edge `Path`.

### What VariableTextBox / VariableCompletion already offer (for reuse)

- `VariableCompletion` (pure, in ViewModels): finds the unclosed `{{prefix` at the caret and applies an accepted name, closing `}}`.
- `VariableTextBox` (both front-ends, same API): single-line box, colours each `{{token}}` by resolution state through
  `VariableContext.Tokenize`, hover/Ctrl+. popup to see and edit the value (`VariablePopupViewModel`), completion list on `{{` or
  Ctrl+Space from `VariableContext.Suggest`. Used today by the request editor, key-value and form-data editors.
- Limit for flows: `VariableContext` is built for a request id over `IVariableScopeProvider` (local, environment, collection, globals,
  dynamic). It knows nothing of **flow variables** (initial variables, `setVariable` targets, `forEach` item variables and
  `{item}Index`, sub-flow output variables, script locals), nor of JSON paths or header names. Decided item B will need a flow scope
  layer; several proposals below (F-05, F-13, F-17) produce the data that layer can suggest.

## 2. Proposals

Ordered by value over effort. Effort: S (under a day, one card), M (two to four cards), L (an ADR or a Core change plus several cards).
"Both" means the Avalonia and WinUI views; most items also touch `Yaapic.ViewModels.Flows` and need view-model tests. Model: the
suggested model for the implementing session (`sonnet` for well-bounded view work, `opus` for interaction design, Core or ADR work).

| Id | Title | Problem | Proposal | Effort | Impact | Front-ends | Model |
|----|-------|---------|----------|--------|--------|------------|-------|
| F-01 | Avalonia: leave the canvas with Escape | Avalonia canvas handles Tab (node cycling) with no exit: a keyboard trap. WinUI already has Escape. | Port `OnCanvasKeyDown` (Escape / Shift+Escape moves focus out) to Avalonia `FlowCanvas`. Document Escape in the canvas help text. | S | High (a11y defect) | Avalonia | sonnet |
| F-02 | Issues visible in every mode | Run is disabled by errors, but the issue list lives only in flow mode; with a node selected the user gets no reason. | Toolbar issue pill ("2 errors, 1 warning", severity glyph + text) next to Run; click opens a flyout with the same `FlowIssueRow` list (click selects the node). Run tooltip / `AutomationProperties.HelpText` says why it is disabled. Reuses `FlowIssuesViewModel`. | S | High | Both | sonnet |
| F-03 | Issue markers on nodes and in the node inspector | Validator issues tied to a node (empty script, unreachable, open error port, bad range, missing sub-flow input) are invisible on the canvas. | In `FlowCanvasViewModel.Sync`, set `HasWarning`/`WarningText` (and a new `HasError`) from `FlowValidator` issues per `NodeId`, not only missing request/flow; error vs warning glyph. Show the selected node's issues at the top of the node inspector. | S | High | Both | sonnet |
| F-04 | Context-aware labels and help in block forms | The check/assignment/for-each "Name" field means header name, JSON path, variable name or template depending on the source, but always reads "Name". Users do not know a check reads the incoming payload. | Label and placeholder follow the source (`Header name`, `JSON path, e.g. $.results[0].name`, `Variable`, `Text with {{variables}}`); hide the field for `status`. One caption line under the source combo: "Reads the response that arrived on this node's input". Pure view-model texts (`FlowTexts`). **Prerequisite polish for decided item B**: B then plugs the right completion per field kind. | S | High | Both | sonnet |
| F-05 | Flow shortcuts and hints | Ctrl+S does nothing in Flows; no run shortcut; tooltips show no keys. | Ctrl+S save, F5 / Ctrl+Enter run, Shift+F5 stop, Ctrl+A select all nodes, Ctrl+0 fit, Ctrl+= / Ctrl+- zoom, F2 rename the selected node (focus the name field). Tooltips carry the key. Amend the ADR 0031 "Ctrl+S keeps doing nothing" line. | S | High | Both | sonnet |
| F-06 | Node to results link | After a run, clicking a node shows nothing about its outcome; the link only goes results to canvas. | Selecting a node while results exist selects its last step row (expanding the panel if collapsed); node tooltip shows outcome, port, duration and error first line. Both from `Steps` in `FlowsViewModel`. | S | Medium-high | Both | sonnet |
| F-07 | Canvas context menu | Right click is ignored; every node action lives in the toolbar or inspector. | Right click on a node: Rename, Duplicate, Delete, Open request / Open flow, Select in results. On an edge: Delete. On the background: Add node here (submenu by kind, placed at the pointer), Paste (with F-09), Fit. Needs `AddNodeAt(x, y)` in the canvas VM. Also reachable with Shift+F10 / the Menu key for keyboard users. | M | High | Both | sonnet |
| F-08 | Drop a connection on empty space to create a node | Dropping a pending edge on the background discards it silently; building a chain means Add node, move, connect, every time. | Releasing a connection on empty canvas opens the kind menu at the pointer; the chosen node is created there, snapped, and connected from the dragged port, as one undo step. Releasing on an invalid target shows a short reason (status line or tooltip) instead of nothing. | M | High | Both | opus |
| F-09 | Copy, paste and duplicate nodes | No copy/paste (ADR 0031 out of scope); repeating a request + assert pair is manual. | Ctrl+C / Ctrl+V / Ctrl+D on the selection: nodes and the edges between them, new ids, pasted offset by two grid steps or at the pointer; clipboard as flow YAML text so it works across flows (and across the two apps). Small ADR 0031 amendment. | M | High | Both | opus |
| F-10 | Step details show the response | Request steps show only a status code; to see the body the user must re-send the request elsewhere. Writing checks blind is the main source of failed asserts. | Keep a bounded snapshot of the emitted `FlowPayload` per step in the app (status, headers, body capped e.g. 256 KB, never in reports, ADR 0032 amendment). Step details gain Response (body with the existing response viewer, headers) and Request (method, URL) tabs, plus "Open request". **Feeds decided item B**: JSON paths and header names of the last run can be suggested in check fields. | M | High | Both + Core | opus |
| F-11 | Flow variables after a run | Final variables are kept as names only; debugging `setVariable`, `forEach` and script locals means `console.log`. | In the app only, keep the final flow-variable values in memory (not in `FlowRunResult` reports) and show a Variables tab in the results panel (name, value, set by node). Mask values whose name matches the existing secret rule, if any. **Feeds decided item B**: known flow variable names for completion. | M | High | Both + Core | opus |
| F-12 | Smarter "Add node" placement | New nodes land at the viewport centre, unconnected, often far from where the user works. | With one node selected, place the new node one column to its right and connect it from its first output port without an edge; otherwise keep the centre rule. Same undo step. Pairs with F-07 "Add node here". | S | Medium-high | VM only | sonnet |
| F-13 | Empty-flow guidance and starter templates | A new flow is a lone Start node with no hint of what to do next. | Canvas overlay while the flow has only Start: "Drag from Start's port or use Add node" + Add request. Optional "New from example" in the list using the wiki's SWAPI flows (condition, script, loop, sub-flow). | S (hint) / M (templates) | Medium | Both | sonnet |
| F-14 | Flow list: search, rename, last run | The list has no search, no in-place rename, no context menu, no sign of the last run. | Search box above the list (filter by name); F2 / double click renames; context menu New, Duplicate, Rename, Delete; a small outcome glyph (passed/failed, with text) for the last run of the session. | S-M | Medium | Both | sonnet |
| F-15 | Sub-flow navigation | "Open flow" replaces the current flow with no way back; double click does nothing. | Double click a sub-flow node (or request node) opens its target; a breadcrumb "Parent > Child" above the canvas with Back (Alt+Left). Optional: "Edit inputs" summary on the node subtitle (`3 inputs mapped`). | S-M | Medium | Both | sonnet |
| F-16 | Accessibility parity of edges (Avalonia) | Avalonia `FlowEdgeLayer` exposes no automation element for edges; WinUI names each edge and gives its run status. | Expose edges through an automation peer of `FlowEdgeLayer` (one child per `FlowEdgeViewModel`, name `AccessibleName`, status `RunStateText`), or a hidden `ItemsControl` mirror. | M | Medium (a11y) | Avalonia | opus |
| F-17 | Edge editing and connect feedback | An edge cannot be re-targeted; while connecting, valid targets are not highlighted. | During a connection highlight nodes that `FlowValidator.CanConnect` accepts and dim others; drag the end of a selected edge to re-target it (one undo step). Port labels on hover for single-`out` nodes. | M | Medium | Both | opus |
| F-18 | Rectangle selection | Multi-select needs Ctrl+click on each node; moving a branch is tedious. | Shift+drag (or drag on background with a modifier, keeping plain drag for panning) draws a marquee; Ctrl+A from F-05. ADR 0031 amendment. | M | Medium | Both | opus |
| F-19 | Toolbar polish | Unicode glyphs for undo/redo/fit/zoom; two toolbar rows; "Keep variable values" sits between Save and canvas tools. | Use `YaapicGlyph*` icons; group: Run/Stop + issue pill (F-02) / Save + dirty / edit tools / view tools; move "Keep variable values" into a Run split-button menu (with "Run with environment ..." later). | S | Medium | Both | sonnet |
| F-20 | Align and tidy | No alignment helpers; flows built by hand drift. | Align left/top, distribute horizontally/vertically for the selection; "Tidy" one-shot layered layout (left to right by graph depth, Start first) as one undo step. Pure geometry in `Yaapic.Core.Flows.Canvas`, unit-testable. | M (align) / L (tidy) | Medium | Both + Core | opus |
| F-21 | Re-run a step or from a node | No way to retry one failing request or resume after a fix (ADR 0032 debugging out of scope). | Phase 1 (S): step row actions "Open request" and "Send again" (sends the request alone through the existing request runner, current variables). Phase 2 (L, ADR): "Run from here" starting at the selected node with the payload and flow variables captured by F-10/F-11 at that node in the last run. | S / L | Medium-high | Both + Core | opus |
| F-22 | Session run history | Each run replaces the previous one; comparing before and after a fix is impossible. | Keep the last 5 `FlowRunResult`s per flow in the session; a run picker in the results header; failed-step diff out of scope. | M | Medium-low | Both | sonnet |
| F-23 | Minimap | Flows go up to 500 nodes; with no minimap, orientation relies on Fit. | Bottom-right overlay (toggle), drawn from `FlowGeometry.Bounds`, viewport rectangle draggable. Only worth it once flows of 30+ nodes are common. | M | Low-medium | Both | sonnet |
| F-24 | Disable a node | Turning a branch off means deleting edges. | `enabled: false` on a node: skipped with outcome Skipped and its `out` port followed (or branch ends; decide in ADR). Greyed card. Domain, YAML, runner, CLI change. | M-L | Medium-low | Both + Core + CLI | opus |
| F-25 | Canvas notes and groups | No way to document intent on the canvas (ADR 0031 out of scope). | Sticky-note node kind ignored by the runner, then optional frames. | L | Low-medium | Both + Domain | opus |

### Interaction with the decided items

- **A (resizable inspector)**: F-02 and F-03 move issue information out of the inspector, so the inspector no longer has to be wide
  enough to read issue lists; F-04 shortens the forms (field hidden for `status`). F-10/F-11 belong in the results panel, not the
  inspector, to avoid competing for that width. Persist the inspector width with the results-panel height in the same view state.
- **B (assisted variable input)**: F-04 is the cheap prerequisite (each field declares what it expects: header, JSON path, variable,
  template), so B can choose the right completion source per field instead of only `{{variable}}`. F-10 (payload per step) and F-11
  (flow variable values) give B real data: JSON paths and header names from the last response reaching the node, and flow variable
  names with their last values for the hover popup. B also needs a flow scope layer in `VariableContext` (initial variables,
  `setVariable` targets, `forEach` item and index variables, sub-flow output variables) that static analysis of the definition can
  build without any run.

## 3. Recommended first batch

Small, independent, both front-ends, each one card, mostly view-model work with tests; together they fix the "why can't I run / what
went wrong / how do I do X" friction before the larger canvas work:

1. **F-01** Avalonia Escape exit from the canvas (accessibility defect; do first).
2. **F-02** Issue pill in the toolbar and Run disabled reason.
3. **F-03** Issue markers on nodes and in the node inspector.
4. **F-04** Context-aware labels and help in block forms (ship before or with decided item B).
5. **F-05** Flow keyboard shortcuts (Ctrl+S, F5, Ctrl+A, F2, zoom) with tooltip hints.
6. **F-06** Node to results link.
7. **F-12** Smarter "Add node" placement and auto-connect.
8. **F-07** Canvas context menu (the only M of the batch; unlocks "Add node here" and keyboard access through Shift+F10).

Next batch candidates, in order: F-10 (response in step details, also the best input for B), F-08 (drop a connection on empty space),
F-09 (copy/paste), F-11 (flow variables view), F-14, F-15 (all done, see Status).

## 4. Status

- **F-10 done**: the results panel shows the steps on the left and the selected step's details on the right; a request step adds its
  request line with "Open request", then its response (status line, headers in an expander, body in the read-only code editor,
  pretty-printed as in the response panel). Bodies are cut at 256 KB per step and 16 MB per run (ADR 0032 amendment "Kept details").
  The Request tab of the proposal became the request line; Pretty/Raw, copy and save of the body are not offered there.
- **F-08 done**: releasing a link on empty canvas opens a menu of node kinds at the pointer; the new node is connected from the dragged port in one undo step. An invalid target gives a console warning.
- **F-09 done**: Ctrl+C, Ctrl+X, Ctrl+V and Cut, Copy, Paste in the context menus. The clipboard is in memory (canvas scope, so across flows of the app); the YAML text clipboard of the proposal (across apps) was not done.
- **F-11 done**: a "Variables (n)" toggle in the results header swaps the steps for the final flow variables (name, value, "Set by
  node" or "Initial value"). Secret rows of the flow are masked; vault values inside any value are masked by the runner's redactor.
  Values of sub-flow variables are not shown (only the root flow's).
- **F-13 done (hint only)**: while the flow has only Start, a card at the bottom of the canvas says to drag from Start's port or add a
  request, with an "Add request" button (adds a connected request node after Start). The optional "New from example" templates were not done.
- **F-14 done**: search box above the list, context menu (New flow, Rename, Duplicate, Delete), F2 or double click renames through a
  text prompt, and a last-run glyph (check, cross, square) with a tooltip and accessible name, kept for the session only.
- **F-15 done**: a double click on a sub-flow node opens the called flow (a request node opens its request); a "Parent > Child"
  breadcrumb with a Back button and Alt+Left returns. Unsaved edits are asked about when leaving; a list click clears the trail. The
  optional "3 inputs mapped" node subtitle was not done.
- **F-19 done**: undo, redo, fit and zoom use the app's glyph set (Avalonia gained those paths; WinUI already used Fluent icons); the
  toolbar is grouped with separators (Run with its options menu and the issue pill, Save and dirty marker, edit tools, view tools) and
  "Keep variable values" moved into the menu of the chevron next to Run (a button plus a chevron button, not a split button, so the
  accent style stays). "Run with environment" is not there yet.
- **F-16 done**: Avalonia gives each edge an automation element (an invisible mirror list over the canvas edges) named "{from} {port}
  to {to}" with its run status as item status, as WinUI does on each edge path. The mirror elements are not placed on their curves.
- **F-17 done**: while a link is dragged, the nodes `FlowValidator.CanConnect` accepts are outlined and the others dimmed; the target
  end of the selected edge can be dragged onto another node (one undo step, empty canvas cancels); hovering the lone `out` port of
  start, delay and set-variable nodes shows its label.
- **F-18 done**: Shift or Ctrl with a drag on the background draws a selection rectangle that adds every touched node to the selection;
  a plain drag still pans. ADR 0031 amendment.
- **F-20 done**: `FlowLayout` in `Yaapic.Core.Flows.Canvas` (align left/top, distribute horizontally/vertically, Tidy: columns by
  longest path from Start, loops ignored), each one undo step, from an Arrange toolbar button and the canvas context menus.
- **F-21 phase 1 done**: the step details of a request step offer "Open request" (F-10) and "Send again", which sends that request
  alone with the run's final flow variables and the current environment, collection and global variables, persists nothing and shows
  the new response, tests and console in the details (display only; the stored run and reports are unchanged). Phase 2 ("Run from
  here") is not done.
- **F-22 done**: the last 5 runs of each flow are kept for the session (`FlowRunHistory`), with the kept response bodies of all runs
  capped at 32 MB (oldest runs lose theirs first); a run picker in the results header, shown from two runs, redisplays one. Failed-step
  diff not done. ADR 0032 amendment "Run history and Send again".
- **F-23 deferred**: minimap, only worth it once flows of 30+ nodes are common; Fit covers orientation for now.
- **F-24 deferred**: disabling a node changes the domain, YAML, runner and CLI, and the skipped-versus-ended-branch semantics need an ADR first.
- **F-25 deferred**: canvas notes and groups add a node kind to the domain and YAML for a low-medium gain; revisit after F-24.
- **Export and import done** (not an audit item; a missing feature reported afterwards): "Import / export" under the flow list and in
  its context menu: export the open flow or all flows to a `.flows.yaml` file (called sub-flows included, requests by id and path,
  secret values blanked), import with a Rename / Replace / Skip choice on collisions and a report of missing requests and sub-flows.
  ADR 0031 amendment "Export and import". A command-line import/export is deferred.
