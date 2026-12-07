# ADR 0037: Sub-flows: a flow used as a node of another flow

Status: Accepted

Amends: [ADR 0031](0031-flows.md) (model, file format, editor) and [ADR 0032](0032-flow-execution.md) (execution, results, reports,
command line), which listed sub-flows as out of scope. See also [ADR 0018](0018-collection-runner.md), [ADR 0022](0022-command-line-runner.md).
The cards M9-90 to M9-99 implement it; the still-open cards M9-22 to M9-26 render and test it.

## Context

Flows (ADR 0031, 0032) chain saved requests and logic nodes. Teams repeat the same chains in many flows: log in and keep the token,
create a test user, clean up. Today each flow copies those nodes, and a change to the login chain must be made in every copy. The
product requirement: **a flow must be usable as a block (a node) inside another flow**, with named inputs and outputs, so a chain is
built once and reused.

What exists and is reused: the flat node record with per-kind sections (a new kind is additive), `FlowAssignment` and the value
sources (ADR 0031) to compute input values, the explicit-stack traversal and the 10 000 step guard (ADR 0032), the flow variables as
the iteration data layer, `RunVariableState` for environment, collection and globals, and the `flows/` store that already lists every
flow of the workspace.

## Options considered

1. **How a node references the called flow.**
   - *By flow id (chosen).* The flow id is stable across renames and file moves (a rename moves the file, ADR 0031), so a reference
     never breaks when a flow is renamed. A deleted flow gives a `flowNotFound` validation error and a node error at run time.
   - By name or by file path. Rejected: a rename would silently break every caller.
   - An inline copy of the called flow. Rejected: the duplication this ADR removes.
2. **How a flow declares what it takes and gives.**
   - *Declared inputs (name, optional default) and outputs (name) on the flow, values passed through flow variables (chosen).* An input
     is a flow variable the caller sets before the child runs; an output is a child flow variable read when the child ends. No new node
     kind inside the child, no new script API: every node of the child already reads and writes flow variables.
   - Outputs set by a mapping on each `end` node. Rejected: a child with several `end` nodes, or one that ends by an empty stack,
     would need the mapping repeated or a default; reading variables by name gives one rule.
   - Dedicated `input` and `output` node kinds inside the child. Rejected: more kinds, more ports, and the same information as a list.
3. **Variable scoping.**
   - *An isolated flow-variable scope per call (chosen).* The child starts with its own `variables`, then its inputs; only mapped inputs
     go in, only declared outputs come out. A child cannot read or clobber the caller's flow variables by accident, so a sub-flow behaves
     the same from every caller.
   - A shared scope (the child sees and writes the caller's flow variables). Rejected: hidden coupling, names collide, a sub-flow's
     result depends on who calls it.
4. **Execution.**
   - *A nested run of the same traversal on its own stack, inside the caller's run (chosen):* same `RunStepExecutor`, same
     `RunVariableState`, same cancellation, one step counter for the whole run. Recursion depth is bounded (8), so nesting runs on the
     .NET call stack safely.
   - Flattening the child graph into the caller before the run. Rejected: node ids collide, results lose which call they belong to,
     and inputs/outputs need scope boundaries anyway.
5. **Results and reports.**
   - *One flat step list in start order, nested steps pointing at their sub-flow step (`ParentIndex`, `Depth`), additive report keys,
     schema still `yaapic-flow-run/1` (chosen).* Reports of flows without sub-flow nodes stay byte-identical; readers that ignore unknown
     keys keep working.
   - A tree of steps (`Children` on each step) and schema `yaapic-flow-run/2`. Rejected: every consumer (summary, JUnit, results panel,
     CLI) would walk a tree for a feature most flows do not use, and existing reports would change for no benefit.
6. **File format version.**
   - *Additive keys, still `version: 1` (chosen).* New keys are written only when used, so existing files and their YAML stay identical.
     Flows have not shipped in a release yet (milestone 9 is unmerged), so no older reader exists; and ADR 0031 already makes a reader
     skip an unknown `kind` with a warning, which is the defined behaviour for any future older reader too.
   - `version: 2` with a migration. Rejected: nothing to migrate, and a bump would make every flow file unreadable for older builds
     instead of only the new node.

## Native AOT risks

None new. Domain records and VYaml source-generated DTOs (new `[YamlObject]` types only), Core code with no reflection, no package.
The runtime nesting is plain recursion of an async method, bounded by the depth limit; each nested run keeps its own explicit stack.

## Decision

### Model (amends ADR 0031 "Model")

- New kind `flow` (`FlowNodeKind.Flow`, display name "Sub-flow" / "Sous-flux"): settings `flow` (the called flow id), `inputs`
  (assignments) and `outputs` (output mappings). Input port `in`; output ports `out`, `error` (in that order).

  | Kind (`kind:`) | Settings | Output ports |
  |---|---|---|
  | `flow` | `flow`: id of another flow; `inputs`: `variable` (input name), `source`, `name`; `outputs`: `output`, `variable` | `out`, `error` |

- `FlowNode` gains `Guid? FlowId`, `IReadOnlyList<FlowAssignment> Inputs` (`Variable` is the child's input name; source and name are
  the value sources of ADR 0031, read like a `setVariable` assignment), `IReadOnlyList<FlowOutputMapping> Outputs`
  (`FlowOutputMapping(string Output, string Variable)`).
- `FlowDefinition` gains the flow's **interface**: `IReadOnlyList<FlowInput> Inputs` (`FlowInput(string Name, string? Default)`; a
  `null` default makes the input **required**, an empty string is a valid default) and `IReadOnlyList<FlowOutput> Outputs`
  (`FlowOutput(string Name)`). Names are non-blank, have no leading or trailing space, and are unique within inputs and within outputs (ordinal).
  Any flow can be called; the interface is optional (a flow with none takes and gives nothing).
- Limits: `FlowLimits.MaxSubFlowDepth = 8` (the root flow is depth 0; a call that would run at depth 9 fails).

### Validation (amends ADR 0031 "Validation")

- `FlowValidator.Validate(flow)` (single flow) adds the errors `subFlowMissingId` (a `flow` node without a flow id), `interfaceName`
  (a blank, padded or duplicate input or output name) and applies the assignment rules (`assignmentVariable`, `assignmentSource`) to
  the node's `inputs`; a `flow` node without an edge on `error` gets the warning `errorPortOpen`, as request and script nodes.
- `FlowValidator.ValidateCalls(flow, flows)` (new, pure, Domain): checks the `flow` nodes of `flow` against the other flows of the
  workspace (`flows`, where `flow` replaces its own saved version, so unsaved edits count):
  - errors: `flowNotFound` (the id is not in `flows`), `subFlowCycle` (following `flow` nodes from the called flow leads back to the
    calling flow, a self-call included; depth-first over the call graph with a visited set), `subFlowInvalid` (the called flow has a
    `Validate` error), `subFlowInputMissing` (a required input of the called flow has no mapping row);
  - warnings: `subFlowInputUnknown` (a mapping row names an input the called flow does not declare), `subFlowOutputUnknown` (an output
    mapping names an output the called flow does not declare).
  - `CanRun` is unchanged: no error in `Validate` plus `ValidateCalls`.
- Callers (view model, command line, runner) validate both; the runner refuses a root flow with an error in either.

### File format (amends ADR 0031 "File format")

Still `version: 1`. New keys, written only when non-empty, in this order: flow-level `inputs` (list of `name`, `default`; `default` is
omitted when the input is required) and `outputs` (list of `name`) after `variables`; node-level `flow`, `inputs`, `outputs` for kind
`flow` only. Files without sub-flows are unchanged byte for byte.

```yaml
version: 1
id: 88888888-8888-8888-8888-888888888888
name: Login
variables: []
inputs:
- name: user
  default: alice
- name: password
outputs:
- name: token
nodes: ...
```

```yaml
- id: 99999999-9999-9999-9999-999999999999
  kind: flow
  name: Log in
  x: 300
  y: 120
  flow: 88888888-8888-8888-8888-888888888888
  inputs:
  - variable: password
    source: variable
    name: adminPassword
  outputs:
  - output: token
    variable: authToken
```

### Execution (amends ADR 0032 "Traversal", "Nodes", "Variables")

- A `flow` node runs the called flow **inside the current run**: a nested traversal with its own stack and its own flow-variable list,
  sharing the run's `RunStepExecutor`, `RunVariableState`, options (persistence, limits), cancellation token and step counter.
- **Resolution:** `IFlowResolver.Find(flowId)` (Core port, `ListFlowResolver` over a list of definitions). The app passes the saved
  flows of the workspace (the root runs with its unsaved edits, as today; a called flow runs as saved); the command line passes the
  listing of the same workspace. A missing flow is a node error "The flow of node '{0}' no longer exists."; a called flow with a
  validation error is a node error "The flow '{0}' cannot run: it has errors.". Both go to the `error` port.
- **Inputs:** the child's flow variables start with its enabled `variables`; then each declared input is set, in declaration order, to
  the first value its mapping row reads (on the `flow` node's input payload, with the caller's variable source), else to its default;
  a required input with neither gets no value and the console warning "No value for input '{0}' of flow '{1}'." (static validation
  prevents this for unmapped inputs; it happens when a mapped source reads nothing).
- **Child run:** starts at the child's `start` with an empty payload. The child's `end` ends **the child only**. Its request and script
  nodes see the child's flow variables (resolution order of ADR 0032, with the child's flow layer); environment, collection and
  globals changes go to the shared `RunVariableState` and persist as today.
- **Outputs:** when the child completes, each declared output whose child flow variable exists is copied to the caller's flow variable
  named by its mapping row (no row: the output's own name; a row with an empty `variable`: not copied). An output the child never set
  leaves the caller's variable unchanged and adds the console warning "Output '{0}' of flow '{1}' was not set.".
- **Ports and outcome:** the child status `Completed` -> port `out`, payload = the input payload of the child's `end` node, or the
  `flow` node's own input when the child ended by an empty stack; outcome `Failed` when a nested step failed or errored, else `Passed`.
  The child status `Failed` (an unrouted error inside it) -> port `error`, outcome `Error`, error = the child's error, payload = the
  node's input with that error, no output copied. The depth limit -> node error "Sub-flows are nested more than 8 levels deep." on
  `error`.
- **Guards that stop the whole run:** cancellation (status `Canceled`) and the step guard. The 10 000 step guard counts every executed
  step of the run, nested steps and the `flow` step itself included.
- **Cycles:** rejected statically (`subFlowCycle`); the depth limit is the runtime backstop (a flow edited outside Yaapic, a race between
  saving and running).

### Results and reports (amends ADR 0032 "Results", "Reports")

- `FlowStepResult` gains `int? ParentIndex` (the index of the enclosing `flow` step, `null` at the top level), `int Depth` (0 at the top
  level) and, on `flow` steps, `Guid? CalledFlowId` and `string? CalledFlowName`. `Index` is the **start** order over the whole run
  (unchanged for every other kind, since a node finishes before the next starts); the `flow` step takes its index when it starts and
  its result is added when the child ends. `FlowRunResult.Steps` is one flat list sorted by `Index`; `VariableNames` are the root's.
- `FlowRunProgress` gains `int Depth`; the canvas marks only depth-0 notifications (the `flow` node shows running while its child runs).
- `FlowRunSummary` counts every step, nested ones included.
- JSON (`yaapic-flow-run/1`, additive): a nested step has `parent` (its parent's index) right after `index`; a `flow` step has
  `subFlow` {`id`, `name`} right after `kind`. Both keys are absent otherwise, so reports of flows without sub-flows are unchanged.
- JUnit: a nested step's suite is named `{index} / {sub-flow node names from the top} / {node name}` (for example
  `7 / Log in / Check token`) and has the property `flow` (the name of the flow the node belongs to).

### Command line (amends ADR 0032 "Command line")

`yaapic-cli flow` resolves called flows from the listing of the same workspace (read-only, nothing written). Validation runs
`Validate` and `ValidateCalls` for the root; `requestNotFound` warnings cover the root and every flow it reaches through `flow`
nodes, printed as "warning: {flow name} > {node name}: ..." for called flows. Progress lines of nested steps are indented two more
spaces per depth; a `flow` step's line follows its nested steps and reads `{mark} {index}. {node name} (flow: {called flow name})`.
Options and exit codes are unchanged (a sub-flow error is a validation error, exit 3).

### Editor (amends ADR 0031 "Editor interaction", "Main window section")

- "Add node" lists "Sub-flow". On the canvas a `flow` node shows the flow glyph (`YiFlow`) in its header and the called flow's name as
  summary; a missing flow shows "Missing flow" with the warning colour, as a missing request.
- Inspector of a `flow` node: a flow picker (every other flow of the workspace by name, with a search box) and an **"Open flow"**
  button that selects the called flow in the list (with the unsaved-edits prompt); an **inputs table** with one row per declared input
  of the called flow (input name, a required marker, source picker and name/value, the default as placeholder) plus any stale row
  (an input no longer declared) with a warning and a remove button; an **outputs table** with one row per declared output (output name,
  caller variable, prefilled with the output name; cleared = not copied).
- Flow settings (inspector with nothing selected): below the variables, an **Inputs** table (name, default, "Required" check box that
  clears the default) and an **Outputs** list (name), with add and remove.
- Results panel: nested steps are indented under their `flow` step row, which can collapse its group; selecting a nested row selects
  the top-level `flow` node on the canvas. The issues list shows the new codes.
- Deleting a flow that other flows call asks with the count ("'{0}' is used by {1} other flows; their sub-flow nodes will show 'Missing
  flow'."). Duplicating a flow keeps its `flow` nodes pointing at the same called flows.

### Still out of scope

Passing the payload or the whole flow-variable scope implicitly into a child; running a sub-flow in parallel or in the background;
sub-flows across workspaces; editing a called flow in place inside the caller's canvas; breakpoints. Monitors and load tests of flows
stay out of scope (ADR 0032).
