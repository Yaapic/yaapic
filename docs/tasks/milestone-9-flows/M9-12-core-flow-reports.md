# M9-12: Core: flow run reports (JSON and JUnit)

Status: done
Platform: any
Depends on: M9-09

## Goal

Write a flow run as a JSON report (`yaapic-flow-run/1`) and as JUnit XML for CI (ADR 0032, "Reports").

## Design decisions

- Read first: ADR 0032; `src/Yaapic.Core/Runner/RunReportJson.cs` and `RunReportJUnit.cs` (writer settings, deterministic output,
  timestamps, escaping, `SuggestedFileName`), M6-18 and M6-19.
- `src/Yaapic.Core/Flows/FlowReportJson.cs` (static): `byte[] Write(FlowRunResult result)`, `string SuggestedFileName(FlowRunResult
  result)` (`<flow-slug>-<yyyyMMdd-HHmmss>.json`, slug rules of `docs/file-format.md`, fallback `flow`, start time in UTC).
  `Utf8JsonWriter`, indented, UTF-8 without BOM, `\n`. Shape, keys in this order:
  `schema` ("yaapic-flow-run/1"), `flow` {`id`, `name`}, `startedAt` (ISO 8601 round trip UTC), `durationMs`, `status` (camel-case
  `RunStatus`), `error` (or null), `summary` {`steps`, `requestsSent`, `stepsFailed`, `stepsInError`, `testsPassed`, `testsFailed`},
  `variables` (the names only), `steps`: [{`index`, `nodeId`, `name`, `kind` (file name of the kind), `outcome` (camel case), `port` (or
  null), `durationMs`, `request` (null, or {`method`, `url` (the template), `status`, `sizeBytes`}), `tests` [{`name`, `passed`,
  `message`}], `error`}]. Console lines are not written (same as the Runner report).
- `src/Yaapic.Core/Flows/FlowReportJUnit.cs` (static): `byte[] Write(FlowRunResult result)`, `SuggestedFileName` (`.xml`). One
  `<testsuites name="{flow name}">`; one `<testsuite name="{index} / {node name}">` per step that has tests or an error, with
  `tests`, `failures`, `errors`, `time`, `timestamp`; `<properties>`: `kind`, and for request steps `method`, `url`, `status`; one
  `<testcase>` per test (`<failure message=...>` when failed); a step error as `<testcase name="step">` with `<error message=...>`.
  Same writer settings and helpers as `RunReportJUnit` (extract a shared internal helper when the code would otherwise be copied).

## Out of scope

Saving files (the view model and the command line do it), HTML.

## Acceptance criteria

- [x] Tests in `Yaapic.Core.Tests/Flows/`: the JSON text of a fixed three-step result (request passed with two tests, assert failed,
  condition) equals an expected literal; `JsonDocument` parses it; variable values never appear (a result whose variable name is
  `token` contains `"token"` once and no value); JUnit text of the same result equals an expected literal and `XmlReader` parses it;
  steps without tests or error are not in the JUnit file; suggested file names for a name with spaces and an empty slug.
- [x] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(core): write flow run reports`
