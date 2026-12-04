# M9-70: Infrastructure: Anthropic Messages provider

Status: todo
Platform: any
Depends on: M9-62

## Goal

`AnthropicMessagesProvider`, the `IAiProvider` adapter for the Anthropic Messages API over `HttpClient`, streaming with the milestone 7
`SseReader` (ADR 0036, "Providers", item 1, and "Transport rules").

## Design decisions

- Read first: ADR 0036; `src/Yaapic.Core/Realtime/Sse/SseReader.cs` and `SseEvent`; the SSE connector of M7-22 (how it builds its
  `HttpClient` and reads the stream).
- `src/Yaapic.Infrastructure/Ai/AnthropicMessagesProvider.cs`, constructor `(HttpMessageHandler handler, Uri baseUrl, string apiKey,
  TimeProvider time)`; it owns an `HttpClient` with `Timeout = Infinite`; the handler is created by the factory (M9-82) with
  `AllowAutoRedirect = false`, `UseCookies = false`.
- `StreamAsync`: `POST {base}/v1/messages`, headers `x-api-key`, `anthropic-version: 2026-10-21`, `accept: text/event-stream`, JSON body
  `{ "model", "max_tokens", "system", "messages": [{"role": "user"|"assistant", "content": "<text>"}], "stream": true }`, sent with
  `HttpCompletionOption.ResponseHeadersRead`. No `temperature`/`top_p`/`top_k`.
  - Non-2xx: read up to 64 KiB of body, take `error.message` (fallback: reason phrase), map status (400 `BadRequest`, 401
    `Unauthorized`, 403 `Forbidden`, 404 `ModelNotFound`, 413 `RequestTooLarge`, 429 `RateLimited`, 500 and other 5xx `ServerError`,
    529 `Overloaded`); `retry-after` seconds (or HTTP date) to `RetryAfter`, capped at 10 min.
  - 2xx: `SseReader.ReadAsync` over the content stream; per event `data` JSON (source-generated DTOs, unknown members ignored):
    `message_start` -> `AiUsage(input_tokens, output_tokens?)`; `content_block_delta` with `delta.type == "text_delta"` ->
    `AiTextDelta`; other delta types ignored; `message_delta` -> `AiUsage(null, output_tokens)` and remember `stop_reason`;
    `message_stop` -> `AiCompleted` (`end_turn`/`stop_sequence` `EndTurn`, `max_tokens` `MaxTokens`, `refusal` `Refused`, else `Other`);
    `ping` ignored; `error` -> throw with the mapped `error.type` (`overloaded_error` `Overloaded`, `rate_limit_error` `RateLimited`,
    `api_error` `ServerError`, else `InvalidResponse`). A stream that ends without `message_stop` throws `InvalidResponse` ("The answer
    ended early.").
  - Time limits: 60 s to headers, 60 s without an SSE event or text byte (a linked `CancellationTokenSource` reset at each event,
    timers from `TimeProvider`), 10 min total; each gives `Timeout` (a user cancel stays `OperationCanceledException`).
  - `HttpRequestException` and `IOException` -> `Network` with the message.
- `ListModelsAsync`: `GET {base}/v1/models?limit=100`, then `after_id=last_id` while `has_more`, at most 5 pages; returns `data[].id`
  in order. Same error mapping.
- The API key is never part of an exception message or a log line.

## Out of scope

OpenAI-compatible endpoints (M9-71).

## Acceptance criteria

- [ ] Tests with a fake `HttpMessageHandler` (no network): request URL, headers and body JSON exact; a canned stream with
  `message_start`, two text deltas, a thinking delta (ignored), `message_delta`, `message_stop` gives the expected events; `refusal` and
  `max_tokens` stop reasons; mid-stream `error` event; early end; each HTTP status mapping with `retry-after`; idle timeout with a fake
  `TimeProvider`; user cancellation; model list paging stops at 5 pages; the key does not appear in any exception message.
- [ ] Architecture tests green, 0 warnings, XML docs, all tests green; AOT publish of one app still 0 IL2xxx/IL3xxx warnings.

## Suggested commit message

`feat(infra): add the Anthropic Messages AI provider`
