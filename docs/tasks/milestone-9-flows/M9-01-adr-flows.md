# M9-01: ADR 0031: flows: model, file format and canvas editor

Status: done
Platform: any
Depends on: none

## Goal

Write ADR 0031, the reference for what a flow is (nodes, ports, edges, value sources, checks), how it is stored
(`flows/<slug>.flow.yaml`), how the canvas geometry and the editor interaction are split between Core, ViewModels and the two App
projects, and where flows show in the main window. Docs only. The decisions below are final.

## Design decisions (to record in the ADR)

- **Model.** `FlowDefinition` (id, name, initial variables, nodes, edges); `FlowNode` (id, kind, name, x, y and the settings of its kind);
  `FlowEdge` (id, from node, output port, to node). Kinds and fixed output ports: `start` (`out`), `end` (none), `request` (`out`,
  `error`), `script` (`out`, `error`), `condition` (`true`, `false`), `forEach` (`item`, `done`), `delay` (`out`), `setVariable`
  (`out`), `assert` (`pass`, `fail`). Every kind but `start` has one input.
- **Options considered**: request reference by id (chosen) vs inline copy; workspace files (chosen) vs `.yaapic/` vs inside a collection;
  one flat node record with per-kind sections (chosen) vs polymorphic YAML; canvas logic in Core/ViewModels (chosen) vs per toolkit vs a
  package; built-in panels and shapes (chosen) vs Win2D/SkiaSharp.
- **Value sources** `status`, `header`, `body` (ADR 0028 JSON path), `variable`, `text`; **checks** with the seven ADR 0028 operators
  plus `greaterThan` and `lessThan`; condition `match` `all`/`any`; assert `label`.
- **Validation** errors and warnings (one start, edge integrity, duplicate edges, settings ranges, 500 nodes / 1 000 edges; unreachable
  nodes, missing requests and unconnected `error`/`fail` ports are warnings). Cycles allowed.
- **File format** with a full example, per-kind keys, unknown kinds skipped with a listing warning, no secrets.
- **Geometry**: grid 20, node 200 wide and `40 + 24 × max(1, outputs)` high, port positions, Bézier rule, hit-test tolerances and
  priority, viewport (zoom 0.25 to 2, wheel factor 1.1, Fit, 100 %).
- **Interaction**: connect from an output port, drag, select, pan, keyboard (Delete, arrows, Ctrl+Z/Y, Tab), the inspector "Next node"
  pickers as the non-pointer way to connect, "Add node" menu, accessible names.
- **Main window**: `ShellSection.Flows`, rail entry between Runner and Load test (`YiFlow`), palette entries, layout (list 180, inspector
  260, results below), request picker, Save / dirty / `ConfirmUnsavedAsync`, run badges on the canvas.
- **Native AOT**: VYaml DTOs; framework controls only; WinUI positions node containers from code-behind (no binding in setters); spike
  M9-03.
- **Out of scope** as listed in the ADR.

## Out of scope

Code, UI. `docs/adr/README.md` lists ADR 0031 (added by the milestone 9 merge step).

## Acceptance criteria

- [x] `docs/adr/0031-flows.md` contains every decision above (status Accepted, the options considered, Native AOT notes).
- [x] No code changed; the build still has 0 warnings.

## Suggested commit message

`docs(adr): add ADR 0031 flows`
