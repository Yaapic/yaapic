# M9-90: ADR 0037: sub-flows

Status: done
Platform: any
Depends on: M9-01, M9-02

## Goal

Write ADR 0037, the reference for using a flow as a node of another flow (product requirement added after M9-21): the `flow` node
kind, the flow interface, scoping, execution, results, reports, command line, file format and editor. Docs only. The decisions are
final.

## Design decisions (recorded in the ADR)

- Node kind `flow` ("Sub-flow") referencing another flow **by id** (rename-safe); ports `out`, `error`.
- Interface on the flow: `inputs` (name, optional default; no default = required) and `outputs` (name). Inputs mapped at the call site
  with `FlowAssignment` rows; outputs read from the child's flow variables when it ends and copied to caller variables (mapping rows,
  default = same name).
- Isolated flow-variable scope per call; environment, collection and globals shared through `RunVariableState` as today.
- Nested traversal in the same run: shared step counter (10 000 guard), depth limit 8, static cycle check in a new
  `FlowValidator.ValidateCalls`, `flowNotFound`.
- Results: flat step list in start order with `ParentIndex`/`Depth`; JSON stays `yaapic-flow-run/1` with additive keys; JUnit suite
  names with the sub-flow path.
- CLI resolves called flows from the same workspace; exit codes unchanged. File format: additive keys, still `version: 1`.
- Editor: flow picker with "Open flow", input/output mapping tables, interface editing in the flow settings, nested results rows.
- Options considered: reference by name/path or inline copy, `end`-node output mapping, input/output node kinds, shared scope,
  flattening, a step tree with schema `/2`, a file version bump (all rejected, reasons in the ADR).
- ADR 0031 and 0032 "Out of scope" lines point to ADR 0037.

## Out of scope

Code. The implementation cards M9-91 to M9-99.

## Acceptance criteria

- [x] `docs/adr/0037-sub-flows.md` contains every decision above (status Accepted, options considered, Native AOT notes);
  `docs/adr/README.md` lists it; ADR 0031 and 0032 point to it.
- [x] No code changed; the build still has 0 warnings.

## Suggested commit message

`docs(flows): sub-flows ADR 0037 and cards`
