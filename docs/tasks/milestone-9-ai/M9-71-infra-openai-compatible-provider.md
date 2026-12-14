# M9-71: Infrastructure: OpenAI-compatible provider

Status: done
Platform: any
Depends on: M9-62, M9-70

## Goal

`OpenAiCompatibleProvider`, the `IAiProvider` adapter for Chat Completions endpoints (OpenAI, Ollama, LM Studio, any compatible server)
over `HttpClient` and `SseReader` (ADR 0036, "Providers", item 2).

## Design decisions

- Read first: ADR 0036; M9-70 (same structure, time limits, error mapping helper: extract it to an internal `AiHttp` helper shared by
  both adapters rather than copying it).
- `src/Yaapic.Infrastructure/Ai/OpenAiCompatibleProvider.cs`, constructor `(HttpMessageHandler handler, Uri baseUrl, string? apiKey,
  TimeProvider time)`.
- `StreamAsync`: `POST {base}/chat/completions` (base already ends with `/v1` for the presets; the URL is `base` + `/chat/completions`
  with one slash), `Authorization: Bearer {key}` only when a key is set, body `{ "model", "messages": [{"role": "system", "content"},
  ...], "max_tokens", "stream": true, "stream_options": {"include_usage": true} }`.
  - SSE `data` values: `[DONE]` ends the stream; otherwise a JSON chunk: `choices[0].delta.content` -> `AiTextDelta` (null and empty
    skipped); `choices[0].finish_reason` remembered (`stop` `EndTurn`, `length` `MaxTokens`, `content_filter` `Refused`, other `Other`);
    `usage.prompt_tokens`/`completion_tokens` -> `AiUsage`; a chunk with `error` -> `InvalidResponse` with `error.message`.
    `AiCompleted` is yielded at `[DONE]`, or at end of stream when a finish reason was seen; otherwise `InvalidResponse`.
  - HTTP errors as M9-70, with 503 `Overloaded`; message from `error.message` (string), or `error` when it is a string (Ollama).
- `ListModelsAsync`: `GET {base}/models`, `data[].id` (sorted ordinal); same error mapping.

## Out of scope

Provider-specific extras (OpenAI Responses API, Ollama native `/api/chat`), tools, images.

## Acceptance criteria

- [x] Tests with a fake handler: request with and without key; canned OpenAI stream with usage in the last chunk; canned Ollama stream
  without usage (no `AiUsage`, completes on `[DONE]`); `length` and `content_filter`; error body as object and as string; 401, 404,
  429 with `retry-after`, 503; model list; idle timeout; cancellation.
- [x] The shared helper is used by both adapters (M9-70 tests still green); architecture tests green, 0 warnings, XML docs, all tests
  green.

## Suggested commit message

`feat(infra): add the OpenAI-compatible AI provider`
