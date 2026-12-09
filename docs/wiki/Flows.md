# Flows

A flow chains saved requests and small logic blocks on a canvas: send a request, check the response, branch, loop over a list, wait, set
a variable. Use it when a test needs several requests in order and a script for each step would be too much.
For worked examples with a public API, see [Flow examples](Flows-Examples).

**Before you start:** a workspace with saved requests (the Bookstore API sample works) and the servers they call.
For step-by-step examples with a public API, see [Flow examples](Flows-Examples).

![The Flows view with the Checkout flow on the canvas, the flow settings on the right and the results of a run below](images/26-flows-overview.png)

## Create a flow

1. Select **Flows** in the rail on the left.
2. Select **New flow**. The canvas shows one **Start** node.
3. In the inspector, type a name in **Flow name**.
4. Select **Save**.

A flow with only its Start node shows a hint on the canvas: drag from the output port of Start to create the next node, or select
**Add request** to add a request node after Start.

The flow is saved as a file in the `flows` folder of the workspace, so it can go into Git. Switching to another flow or closing Yaapic
with unsaved changes asks whether to save them.

### The flow list

Type in **Search flows** above the list to keep only the flows whose name contains the text. Right-click a flow (or press
<kbd>Shift</kbd>+<kbd>F10</kbd>) for **New flow**, **Rename**, **Duplicate**, **Delete** and the export and import entries (see
[Export and import flows](#export-and-import-flows)). <kbd>F2</kbd> or a double click on a flow renames
it: an unedited flow is saved with its new name at once; with unsaved edits the new name joins them. A flow you ran in this session shows
a check mark (passed), a cross (failed or a failed test) or a square (stopped) next to its name; the glyph has a tooltip and an accessible
name with the same text, and it resets when you close Yaapic.

## Build a flow on the canvas

### With the mouse

1. Select **Add node** and choose a kind. The node appears at the centre of the view and is selected.
2. Drag a node by its header to move it. Nodes snap to a 20-unit grid.
3. Press on the small circle on the right of a node and release on another node to join them. The link carries what the first node
   produced to the second.
4. Select a node or a link and press <kbd>Delete</kbd> to remove it. The **Start** node cannot be removed.
5. Drag the background, or use the middle button anywhere, to pan. Use the mouse wheel to zoom, **Fit to view** to see every node and
   **100 %** to reset the zoom.

Release a link on empty canvas to pick the kind of a new node, created there and connected. A link released on a node it cannot reach is reported in the console.
While you drag a link, the nodes it can join are outlined and the others are faded. To move the end of an existing link, select the link,
then drag its arrow end onto another node. Point at the circle of a node with a single output to see the name of that output.

Hold <kbd>Ctrl</kbd> or <kbd>Shift</kbd> while selecting to select several nodes and move them together. Hold <kbd>Shift</kbd> or
<kbd>Ctrl</kbd> and drag on the background to draw a rectangle: every node it touches is added to the selection.

**Arrange** in the toolbar lines up the selected nodes (**Align left**, **Align top**, **Distribute horizontally**, **Distribute
vertically**) or, with **Tidy layout**, places the whole flow in columns from left to right, Start first. The same entries are in the
context menu (Arrange when several nodes are selected, Tidy layout on the background). **Undo** and **Redo** (or
<kbd>Ctrl</kbd>+<kbd>Z</kbd> and <kbd>Ctrl</kbd>+<kbd>Y</kbd>) go back up to 50 changes.

### With the keyboard

| Key | What it does |
|---|---|
| <kbd>Tab</kbd> and <kbd>Shift</kbd>+<kbd>Tab</kbd> | Select the next or previous node |
| Arrow keys | Move the selected nodes by one grid step |
| <kbd>Delete</kbd> | Remove the selected nodes and links |
| <kbd>Ctrl</kbd>+<kbd>C</kbd>, <kbd>Ctrl</kbd>+<kbd>X</kbd>, <kbd>Ctrl</kbd>+<kbd>V</kbd> | Copy, cut and paste nodes with the links between them (never Start) |
| <kbd>Ctrl</kbd>+<kbd>Z</kbd>, <kbd>Ctrl</kbd>+<kbd>Y</kbd> | Undo and redo |
| <kbd>Esc</kbd> | Leave the canvas |

You can also make every link without a pointer: select a node and, under **Next nodes** in the inspector, pick the node that follows
each of its output ports.

![The inspector of a Request node: its name, the request picker, the Open request button and the next node of each output port](images/26-flows-request-inspector.png)

## Node kinds

Each node has an input on the left and one or more outputs (ports) on the right. A node with a single `out` port shows no port name.

| Node | What it does | Outputs |
|---|---|---|
| **Start** | Where the flow begins. Every flow has one | `out` |
| **End** | Stops the whole run | none |
| **Request** | Sends a saved request. Pick it in **Request** (use **Search requests** to filter). **Open request** shows it in a tab | `out`, `error` |
| **Script** | Runs a JavaScript or Lua block once, with the response the node received | `out`, `error` |
| **Condition** | Checks the response and follows `true` or `false` | `true`, `false` |
| **For each** | Takes a JSON array and runs what follows once per item, then `done` | `item`, `done` |
| **Delay** | Waits for **Delay (ms)**, from 0 to 60000 | `out` |
| **Set variable** | Stores values in flow variables | `out` |
| **Assert** | Each check is a test; follows `pass` when all pass, `fail` otherwise | `pass`, `fail` |
| **Sub-flow** | Runs another flow | `out`, `error` |

A request node follows `out` when it got a response, even a 500, and `error` when the request could not be sent. Connect `error` to
a node that handles it. A run stops with status **Failed** when an `error` port has no link.

### Checks and values

**Condition** and **Assert** use **Checks**. Select **Add check**, then set:

| Field | What it does |
|---|---|
| **Source** | **Status**, **Header**, **Body**, **Variable** or **Text** |
| **Name** | The header name, a JSON path such as `user.id` or `$.items[0].sku` (empty means the whole body), or a variable name |
| **Operator** | equals, not equals, contains, does not contain, matches regex, exists, is missing, greater than, less than |
| **Value** | What to compare with. `{{variables}}` are resolved first |
| **Label** | **Assert** only: the test name. Empty means a generated name |
| **Enabled** | Clear it to skip the check |

**Match** chooses **All checks** or **Any check** for a condition. **Set variable** uses **Assignments** with the same **Source** and
**Name** fields and an **Into variable** name.

### Variables in a flow

**Initial variables** (in the inspector when nothing is selected) are the flow's own variables. In a request, `{{name}}` finds a value in
this order: values set by a script, the flow variables, the active environment, the collection, globals. **For each** sets the variable
named in **Item variable** (default `item`) to the current item and `itemIndex` (the item variable name followed by `Index`) to its
position, starting at 0. A script sets a flow variable with `yaapic.variables.set("name", value)` and reads one with
`yaapic.variables.get("name")`.

To reuse a value in a later block:

- Write `{{name}}` in a **Text** source, a check **Value** or the URL, headers or body of the request a **Request** block sends. Typing
  `{{` lists the variables the block can see: flow inputs, initial variables, loop variables, what earlier blocks set (including the
  `yaapic.variables.set("name", ...)` calls of earlier scripts) and, after a run, the other variables seen in that run.
- With the **Variable** source, type the name, `token` or `{{token}}`; spaces around it are ignored. Names are case-sensitive.
- In **Set variable**, the button under each assignment copies its `{{name}}` reference.
- **Open request** on a request block opens the saved request knowing the variables of that block, so its `{{name}}` is coloured and
  suggested too.

A `{{name}}` shown as unresolved tells why: the block that sets it runs later or on another branch, or no earlier block sets it.
A name a script builds at run time (`yaapic.variables.set(prefix + "Id", ...)`) is only known after a run.

Flow variables exist during one run and are never saved.

## Reuse a flow as a sub-flow

A **Sub-flow** node runs another flow of the workspace, so a chain like "log in" is built once.

1. Open the flow you want to reuse. With nothing selected, add rows under **Inputs** (a name, a **Default**, or **Required**) and
   **Outputs** (a name). Save it.
2. In the calling flow, add a **Sub-flow** node and pick the flow in **Flow** (use **Search flows** to filter). **Open flow**, or a double
   click on the node, jumps to it. A path such as **Parent > Child** appears above the canvas with a **Back** button
   (<kbd>Alt</kbd>+<kbd>Left</kbd>) that returns to the calling flow. Leaving a flow with unsaved changes asks first; choosing a flow in
   the list starts a new path. A double click on a Request node opens its saved request.
3. Under **Inputs**, give each input a source and a value. Under **Outputs**, check the name of the variable that receives each output
   (it starts as the output name; clear it to ignore the output).
4. Connect `out` to the next node and `error` to a handler.

The called flow has its own variables: it sees only its inputs, and the caller sees only its outputs. A flow cannot call itself,
directly or through other flows, and calls nest at most 8 levels. If you delete a flow that others call, Yaapic tells you how many flows
are affected; their Sub-flow nodes then show **Missing flow**.

## Run a flow

1. Select **Run**. Each node shows its state as a colour and a badge (and a count when it ran more than once):
   - running: a pulsing outline;
   - passed: green;
   - failed or error: red;
   - skipped: grey;
   - not reached: dimmed.

   Links have colours too: the link being travelled now is animated with marching dashes, links taken are green, a link taken after a
   failure is red, and links not taken are faded. The badges and the status read by a screen reader carry the same information, so
   colour is never the only signal. Animations follow the Windows **Animation effects** setting; on macOS and Linux set
   `YAAPIC_REDUCE_MOTION=1` to turn them off.
2. Select **Stop** to end the run early. The status is **Stopped** and the steps already done stay in the results.

Only one flow runs at a time. You can show another section while it runs. **Keep variable values**, in the menu next to **Run**, saves
changes that scripts make to the environment, collection and globals, as in the [Collection runner](Collection-Runner).

Before it runs, Yaapic checks the flow. Errors, such as no start node, a request node without a request or a call cycle, block the run
and are listed. Warnings, such as a node that is never reached or a request that no longer exists, do not.

## Results

The **Results** panel below the canvas lists every step in order with its outcome, the port it took and its duration, and a summary
(steps, requests, tests passed, failures). Use **All** and **Failed** to filter. Select a step to select its node and show it at 100 %. Use the arrow at the top right of the panel to collapse it and give the canvas more room. A Sub-flow step
holds the steps of the called flow, indented below it, and can be collapsed.

The details of the selected step show next to the list: its error, tests and console lines, and for a request step the method and URL,
**Open request**, **Send again**, and the response it received (status, headers and body), so you can write checks against the real
response. **Send again** sends that request alone, with the flow variables the run ended with and the current environment, collection
and global variables, and shows the new response in the details; nothing is saved, the rest of the flow does not run, and the new
response replaces the old one on screen only (reports and the other runs are unchanged). Bodies over 256 KB are cut, and a run keeps
16 MB of responses at most. Select **Variables** to see the flow variables at the end of the run, with their values and the node that
set each one; secret values are masked.

The app keeps the last five runs of each flow until you quit. Once a flow has two runs, a picker in the results header lists them
(time and outcome, newest first); pick one to see its steps, variables and canvas marks again, for instance to compare before and
after a fix. To bound memory, once the kept responses of all runs pass 32 MB the oldest runs lose their response bodies (their steps
and tests stay). Selecting another flow and coming back shows its latest run.

![The canvas while a run is paused on a Wait node: the running node pulses and the links taken so far are highlighted](images/26-flows-running.png)

![The Results panel after a run: the steps of the Log in sub-flow, a passed request and a failed Check created assertion](images/26-flows-results-failed.png)

## Export a report

Select **Export JSON** or **Export JUnit** after a run. The JUnit file has one test suite per step that has tests or an error. Values of
flow variables are never written to a report.

## Export and import flows

**Import / export** under the flow list (also at the bottom of the flow list's right-click menu) offers:

- **Export flow…** writes the open flow, as you see it (unsaved edits included), to a `.flows.yaml` file. The flows it calls as sub-flows,
  and the flows those call, are written with it, so the file runs anywhere the requests exist.
- **Export all flows…** writes every flow of the workspace to one file.
- **Import flows…** reads a `.flows.yaml` file, or a single `.flow.yaml` file copied from another workspace's `flows` folder.

Requests are not copied into the file: a request node keeps the id of its saved request, and the file lists each request's path
(`Collection/Folder/Request`). On import, a request whose id is not in the workspace is looked up by that path; if exactly one request
has it, the node points to it. Otherwise the node shows **Missing request** and the import report says which request to add or pick.
Bring the requests over with the collection itself (Git, or [Import and export](Import-and-Export)) before or after importing the flows.

When a flow of the file has the id or the name of a flow of the workspace, Yaapic asks what to do with those flows:

- **Keep both (rename)** (the default) imports a copy named "Checkout 2", with a new id when the id was taken.
- **Replace the existing ones** overwrites the existing flow and keeps its id, so the flows that call it still do.
- **Skip them** keeps the existing flow; imported flows that call it now call the existing one.

The report at the end lists the imported flows, then every rename, replacement, skipped flow, request found by its path, missing request
or sub-flow, and flow that has errors to fix before it can run; the same lines go to the console. A file from a newer Yaapic, or one that
is not a flow export, is refused with the reason. Flow variables are plain text in flow files; a variable marked secret is written with
an empty value. Keep tokens in the vault or in secret environment variables and reference them as `{{name}}`.

`yaapic-cli flow` runs flows of a workspace only: to run an exported file in CI, import it into the workspace (or copy its flow documents
into `flows/`) first.

## Run a flow from the command line

`yaapic-cli flow` runs a flow in a terminal or a CI job:

```text
yaapic-cli flow ./sample-workspace --flow "Checkout" --environment local --reporter junit --output flow-results.xml
```

`--flow` takes the flow name (exact case) or its id. The options `--environment`, `--reporter` and `--output` work as for a folder. The
run is read-only and secrets come from `YAAPIC_VAR_<name>` variables. The exit code is 0 when no step failed, 1 when a step failed or
errored, and 3 when the flow has errors. See [Command-line runner](Command-Line-Runner) for the other options and exit codes.

## See also

- [Flow examples](Flows-Examples)
- [Collection runner](Collection-Runner)
- [Command-line runner](Command-Line-Runner)
- [Environments and variables](Environments-and-Variables)
- [Scripting](Scripting)
