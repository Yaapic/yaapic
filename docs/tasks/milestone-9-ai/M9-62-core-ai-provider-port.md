# M9-62: Core: AI provider port and stream model

Status: done
Platform: any
Depends on: M9-61

## Goal

The provider port every assistant feature talks to, its stream events and errors, and a scripted fake for tests (ADR 0036, "Providers").

## Design decisions

- Read first: ADR 0035, ADR 0036; `src/Yaapic.Core/Realtime/Sse/ISseConnector.cs` (port style), `tests/Yaapic.TestDoubles/` (how fakes
  are shaped and shared).
- `src/Yaapic.Core/Ai/`:
  - `AiProviderKind` enum: `Anthropic`, `OpenAiCompatible`; `AiProviderIds` static: `Id(kind)` -> `"anthropic"` / `"openai-compatible"`,
    `TryParse(string, out kind)`.
  - `AiRole` enum: `User`, `Assistant`. `AiMessage(AiRole Role, string Text)`.
  - `AiChatRequest(string Model, string System, IReadOnlyList<AiMessage> Messages, int MaxOutputTokens)`.
  - `AiStreamEvent` abstract record with `AiTextDelta(string Text)`, `AiUsage(int? InputTokens, int? OutputTokens)`,
    `AiCompleted(AiStopReason Reason)`; `AiStopReason` enum: `EndTurn`, `MaxTokens`, `Refused`, `Other`.
  - `AiErrorKind` enum (ADR 0036 list) and `AiProviderException(AiErrorKind Kind, string message, int? HttpStatus = null,
    TimeSpan? RetryAfter = null)` with `bool IsRetryable` (`RateLimited`, `Overloaded`, `ServerError`, `Network`, `Timeout`).
  - `IAiProvider`: `AiProviderKind Kind`, `IAsyncEnumerable<AiStreamEvent> StreamAsync(AiChatRequest request, CancellationToken ct)`,
    `Task<IReadOnlyList<string>> ListModelsAsync(CancellationToken ct)`. Contract (XML docs): exactly one `AiCompleted` ends a successful
    stream; usage may come at any time and more than once (the last value wins); failures throw `AiProviderException`; cancellation
    throws `OperationCanceledException`.
  - `IAiProviderFactory`: `IAiProvider Create(AiProviderKind kind, Uri baseUrl, string? apiKey)`.
- `tests/Yaapic.TestDoubles/Ai/FakeAiProvider`: queue of scripted responses (a list of events, or an exception, optionally with a delay
  between events that honours the token); records every `AiChatRequest` received; `Models` list; `CallCount`. `FakeAiProviderFactory`
  returns it and records the kind, URL and key.

## Out of scope

Real adapters (M9-70, M9-71), the service (M9-72).

## Acceptance criteria

- [x] Tests in `Yaapic.Core.Tests/Ai/`: `IsRetryable` for every kind; `AiProviderIds` round trip and unknown id; the fake replays events
  in order, throws a scripted exception, honours cancellation during a delay, records requests.
- [x] Architecture tests green (Core has no `HttpClient` use in `Ai/`), 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(core): add the AI provider port`
