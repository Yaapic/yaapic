# M9-08: Core: script locals in the scripted send report

Status: todo
Platform: any
Depends on: M9-02

## Goal

Expose the local variables the scripts of a send leave behind, so a flow can copy them into its flow variables (ADR 0032, "Variables").
No behaviour change for the request editor, the Runner or load tests.

## Design decisions

- Read first: ADR 0032; `src/Yaapic.Core/Scripting/ScriptVariableOverlay.cs` (the local layer), `ScriptedRequestSender.cs` (where the
  report is built, aborted and skipped paths), `ScriptedSendReport.cs`.
- `ScriptedSendReport`: `public IReadOnlyList<KeyValueEntry> Locals { get; init; } = [];` ("The local variables the scripts left at the
  end of the send, in first-write order; empty when a script aborted the send.").
- `ScriptVariableOverlay`: a read-only `IReadOnlyList<KeyValueEntry> Locals` snapshot of the local layer (first-write order, last value
  wins, unset names removed), if it has no such member yet.
- `ScriptedRequestSender.SendAsync` fills `Locals` from the overlay on the normal and the skipped paths (a skip in a pre-request script
  keeps what was set before the skip); on the aborted path it stays empty (as `Changes`).
- Nothing reads `Locals` yet (M9-11 does).

## Out of scope

Script engines (no change), flows.

## Acceptance criteria

- [ ] Tests in `Yaapic.Core.Tests/Scripting/` (with the fake engine the scripted sender tests use): a pre-request `set` and a
  post-response `set` of another name give both locals in order; setting the same name twice keeps the last value; `unset` removes it;
  a script error gives empty `Locals`; a skip after a `set` keeps it; environment changes still go to `Changes`, not `Locals`.
- [ ] Existing scripted sender, Runner and load test tests unchanged and green; architecture tests green, 0 warnings, XML docs.

## Suggested commit message

`feat(core): report the local variables of a scripted send`
