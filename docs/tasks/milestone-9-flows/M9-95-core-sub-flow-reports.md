# M9-95: Core: sub-flow steps in the flow reports

Status: done
Platform: any
Depends on: M9-94

## Goal

Write nested steps in the JSON and JUnit flow reports of M9-12 (ADR 0037, "Results and reports"), keeping reports of flows without
sub-flows byte-identical.

## Design decisions

- Read first: ADR 0037; M9-12; `src/Yaapic.Core/Flows/FlowReportJson.cs`, `FlowReportJUnit.cs`.
- JSON, schema still `yaapic-flow-run/1`: on a step with `ParentIndex`, write `parent` (number) right after `index`; on a step with
  `CalledFlowId`, write `subFlow` {`id`, `name`} right after `kind`. Neither key is written otherwise. Steps stay flat, in index order.
- JUnit: a nested step's suite name is `{index} / {names of the enclosing flow steps, outermost first} / {node name}` (the enclosing
  steps are found by following `ParentIndex`); its `<properties>` gain `flow` = the `CalledFlowName` of its parent step. Top-level
  suites unchanged.

## Out of scope

The UI and the command line output.

## Acceptance criteria

- [x] Tests in `Yaapic.Core.Tests/Flows/`: the M9-12 expected literals are unchanged; a fixed result with a `flow` step and two nested
  steps (one nested two levels deep) gives an expected JSON literal (with `parent` and `subFlow`) and an expected JUnit literal (suite
  names with the path, `flow` property); both parse.
- [x] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(core): write sub-flow steps in flow reports`
