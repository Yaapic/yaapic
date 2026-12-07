# M9-09: Core: flow run results, summary and progress

Status: done
Platform: any
Depends on: M9-04

## Goal

The records a flow run produces and reports, with its summary (ADR 0032, "Results").

## Design decisions

- Read first: ADR 0032; `src/Yaapic.Core/Runner/RunResult.cs`, `RunRequestResult.cs`, `RunSummary.cs`, `RunProgress.cs`, `RunStatus.cs`.
- `src/Yaapic.Core/Flows/`:
  - `FlowStepOutcome` enum: `Passed`, `Failed`, `Error`, `Skipped`.
  - `FlowStepResult(int Index, Guid NodeId, string NodeName, FlowNodeKind Kind, FlowStepOutcome Outcome, string? Port, TimeSpan Duration,
    RunRequestResult? Request, IReadOnlyList<TestResult> Tests, IReadOnlyList<ConsoleEntry> Console, string? Error)`.
  - `FlowRunResult(Guid FlowId, string FlowName, DateTimeOffset StartedAt, TimeSpan Duration, RunStatus Status, string? Error,
    IReadOnlyList<FlowStepResult> Steps, IReadOnlyList<string> VariableNames)` (the names of the final flow variables; values are never
    kept in the result).
  - `FlowRunSummary(int Steps, int RequestsSent, int StepsFailed, int StepsInError, int TestsPassed, int TestsFailed, TimeSpan Duration,
    bool RunFailed)` with `bool HasFailures` (`StepsFailed > 0 || StepsInError > 0 || RunFailed`) and
    `static FlowRunSummary From(FlowRunResult result)` (`RequestsSent` counts request steps whose `Request.StatusCode` is not null;
    `RunFailed` is `Status == RunStatus.Failed`).
  - `FlowRunProgress(FlowStepResult? Step, Guid? RunningNodeId, int StepCount)`: `RunningNodeId` set when a node starts, `Step` set
    when it ends.
  - `FlowStepOutcomes` (static): `FlowStepOutcome From(RunRequestOutcome outcome)` (`Passed` -> `Passed`, `Failed` -> `Failed`, `Error` ->
    `Error`, `Skipped` -> `Skipped`); `FlowStepOutcome FromTests(IReadOnlyList<TestResult> tests)` (`Failed` when one failed, else
    `Passed`).

## Out of scope

Producing results (M9-11), reports (M9-12).

## Acceptance criteria

- [x] Tests in `Yaapic.Core.Tests/Flows/`: summary counts for a mixed result (request passed, request in error, assert failed, skipped,
  script with two tests), `HasFailures` false for an all-passed `Completed` run, true for a `Failed` run with no failed step;
  `FlowStepOutcomes` mappings.
- [x] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(core): add flow run results`
