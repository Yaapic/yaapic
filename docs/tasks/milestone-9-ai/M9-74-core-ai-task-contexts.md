# M9-74: Core: context recipes for explain, tests, documentation and chat

Status: done
Platform: any
Depends on: M9-72

## Goal

One place that decides which context parts each remaining feature attaches by default (ADR 0035 "Features" table), so view models only
pass what the editor shows.

## Design decisions

- Read first: ADR 0035 (table), M9-67, M9-68.
- `src/Yaapic.Core/Ai/AiTaskContext.cs`, constructor `(AiContextBuilder builder)`, input record `AiEditorState(HttpRequestDefinition?
  Request, HttpResponseData? Response, SendFailure? Failure, IReadOnlyList<TestResult> Tests, IReadOnlyList<string> VariableNames)`:
  - `ExplainResponse(state, excerptBytes)`: `Request`, then `Response` or `Failure` (one of them is required, else
    `InvalidOperationException`), then `Tests` when any.
  - `GenerateTests(state, excerptBytes)`: `Request` (required), `Response` when present, `Script` (current post-response script), and
    `Variables`. Returns also the target `ScriptLanguage` (the post-response block's language) and `ScriptPhase.PostResponse`.
  - `DocumentFolder(FolderDefinition folder, IReadOnlyList<HttpRequestDefinition> children)`: `Folder`.
  - `DocumentRequest(state)`: `Request`, and `Response` (excerpt 2048 bytes cap whatever the setting).
  - `Chat(state, bool includeRequest)`: `Request` when `includeRequest` and a request is open; nothing else.
  - Each returns `AiTaskPlan(AiTask Task, IReadOnlyList<AiContextPart> Parts, ScriptLanguage Language, ScriptPhase Phase)`.

## Out of scope

UI wiring (M9-80).

## Acceptance criteria

- [x] Tests: for each recipe the exact part kinds and order; required inputs enforced; a Lua post-response block gives a Lua plan; the
  documentation response cap.
- [x] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(core): add the AI task context recipes`
