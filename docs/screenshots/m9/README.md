# Milestone 9 screenshots (Flows view)

Taken from the Native AOT WinUI build (1440 x 900) by `tools/screenshots/Capture-M9.ps1` on the `flows` seed of `Capture-WinUI.ps1`:
the flows "Checkout" (start, two requests, condition, for each, set variable, script, a "Log in" sub-flow, assert, two ends), "Login"
(inputs `user` and `password`, output `token`, one request) and "Draft" (a request node with no request), against the loopback stub on
`127.0.0.1:5199`. Every screen exists in `-dark` and `-light`, English; the French ones are `canvas-fr.png` and `results-fr.png`.

| File | Shows |
|---|---|
| `empty-*` | the Flows section with no flow |
| `canvas-*` | the Checkout flow fitted on the canvas |
| `inspector-request-*`, `-condition-`, `-foreach-`, `-script-`, `-subflow-` | one node selected, its inspector (the sub-flow one shows the input mapping table) |
| `settings-*` | the Login flow settings: the Inputs and Outputs tables |
| `connection-*` | a connection being drawn from the error port of "Create user" |
| `results-*` | a finished run: badges, taken edges, nested sub-flow rows (the "Log in" row is expanded) |
| `results-failed-*` | the same run scrolled to the failed "Check created" step, clicked |
| `issues-*` | the Draft flow with an error in the issues list |

The wiki pictures `docs/wiki/images/26-flows-*.png` are copies of `results-light`, `inspector-request-light` and `results-failed-light`.

## Defects found

No defect blocks the view; nothing was fixed in this card, so the items below are left open.

1. **Backward connections.** A connection whose target lies to the left of its source (for example "Each user" done to "Log in" in the
   seed) leaves the node, swings far out and crosses the canvas; it can leave the visible area although Fit shows every node. Left open
   (layout of the seed is the cause here; routing of backward edges is a design choice of ADR 0031).
2. **Canvas size with the results panel.** The results panel (260 px) leaves a canvas strip where Fit shrinks the 11-node flow to 30 %
   and the node text is unreadable; the splitter resizes it. Left open.
3. **Failed step selection.** Clicking a step row in the results list gives no visible marker on the matching node at the fitted zoom
   (30 %), and the clicked row shows no visible selection highlight in the capture. Left open, not investigated further.
4. **Unmapped sub-flow input.** The source combo box of an input that has a default but no mapping (`user` on "Log in") is blank
   instead of saying the default is used. Left open.
5. **Inspector length.** At 1440 x 900 the sub-flow inspector (inputs and outputs mapping tables) scrolls; its Outputs table is below
   the fold. Expected, listed for information.
