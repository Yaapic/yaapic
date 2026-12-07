# Milestone 9 screenshots (Flows view)

Taken from the Native AOT WinUI build (1440 x 900) by `tools/screenshots/Capture-M9.ps1` on the `flows` seed of `Capture-WinUI.ps1`:
the flows "Checkout" (start, two requests, condition, for each, set variable, script, a "Log in" sub-flow, a 3 s "Wait" delay node, assert, two ends; the failed assertion leads to "Stop"), "Login"
(inputs `user` and `password`, output `token`, one request) and "Draft" (a request node with no request), against the loopback stub on
`127.0.0.1:5199`. Every screen exists in `-dark` and `-light`, English; the French ones are `canvas-fr.png` and `results-fr.png`.

| File | Shows |
|---|---|
| `empty-*` | the Flows section with no flow |
| `canvas-*` | the Checkout flow fitted on the canvas |
| `inspector-request-*`, `-condition-`, `-foreach-`, `-script-`, `-subflow-` | one node selected, its inspector (the sub-flow one shows the input mapping table) |
| `settings-*` | the Login flow settings: the Inputs and Outputs tables |
| `connection-*` | a connection being drawn from the error port of "Create user" |
| `results-*` | a finished run: node and edge states, badges, nested sub-flow rows (the "Log in" row is expanded) |
| `results-failed-*` | the same run filtered on Failed, the "Check created" row clicked: row highlighted, node revealed at 100 %, red edge after the failure |
| `running-*` | a run paused on the "Wait" node (about 2 s in): pulsing node, marching dashes on the edge into it, taken edges green |
| `results-collapsed-*` | a finished run with the results panel collapsed: the canvas is refitted and the summary stays visible |
| `issues-*` | the Draft flow with an error in the issues list |

The wiki pictures `docs/wiki/images/26-flows-*.png` are copies of `results-light`, `inspector-request-light` and `results-failed-light`; `26-flows-running.png` is `running-light`.

## Defects found and fixed

All six defects of the first capture (M9-26 and M9-110) are fixed; the screenshots above were retaken after the fixes (M9-110, M9-111).

1. **Backward connections.** A connection to a node on the left used to swing far out and leave the visible area. Fixed in M9-100
   (commit `50431c2`): backward edges are routed near their nodes and Fit includes the edges. `canvas-*`.
2. **Canvas size with the results panel.** The results panel squeezed the canvas (Fit gave 30 %). Fixed in M9-101 (`a3bb3ee`, the
   panel collapses and the view is refitted while fitted) and M9-104 (`68734b2`, WinUI chevron, first height `min(260, 35 %)`).
   `results-*` (44 %) and `results-collapsed-*`.
3. **Failed step selection.** The capture clicked a canvas node instead of the row (a script error, found in M9-104); the row also
   lacked a clear highlight and the node was not shown. Fixed in M9-101 (`a3bb3ee`, the clicked step is revealed) and M9-104
   (`68734b2`, selected row indicator, selection outline sized to the zoom). `results-failed-*`.
4. **Unmapped sub-flow input.** The source combo of an input with a default but no mapping was blank. Fixed in M9-102 (`173856c`) and
   M9-104 (`68734b2`): it reads "Default: alice" and the value box is disabled. `inspector-subflow-*`.
5. **Inspector length.** The sub-flow inspector scrolled and hid its Outputs table. Fixed in M9-102 (`173856c`) and M9-104
   (`68734b2`): Inputs and Outputs are collapsible sections.
6. **Sub-flow picker placeholder.** The search box under "Flow" showed "Flow" while the node calls "Login", so it read as an unset
   combo box. Fixed in M9-111 (`04a3463`): it reads "Search flows" (Avalonia in M9-112). `inspector-subflow-*`.
