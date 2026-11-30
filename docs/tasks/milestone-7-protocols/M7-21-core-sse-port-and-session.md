# M7-21: Core: SSE port and session

Status: todo
Platform: any
Depends on: M7-08, M7-09, M7-20

## Goal

The SSE connector port and the session that opens the stream, logs each event and stops (ADR 0026, "Common", "SSE").

## Design decisions

- Read first: ADR 0026; M7-18 (the WebSocket session: same state handling and system lines), M7-20 (`SseReader`).
- `src/Yaapic.Core/Realtime/Sse/`:
  - `SseOpenRequest(Uri Url, IReadOnlyList<KeyValueEntry> Headers, TimeSpan ConnectTimeout, string LastEventId)`.
  - `ISseConnector`: `Task<ISseStream> OpenAsync(SseOpenRequest request, CancellationToken ct)`; throws `RealtimeConnectException` (status
    and message "Server answered {status} {reason}"; the first 4 KiB of the body in its `BodyExcerpt`).
  - `ISseStream : IAsyncDisposable`: `Stream Body`, `int StatusCode`.
  - `SseSession : IAsyncDisposable`, constructor `(ISseConnector connector, MessageLog log, TimeProvider time)`: `State`, `StateChanged`,
    `Task ConnectAsync(ProtocolTarget target, CancellationToken ct)` (passes the session's `LastEventId`; logs unresolved names, "Connected
    to {0} in {1} ms" or "Could not connect: {0}" followed by the body excerpt as a second system line when present); a read loop with
    `SseReader` logging each event `Received`, label = type, text = data, details `id` (when not empty) and `retry` (when set), truncated
    flag; `LastEventId` updated from the reader; end of stream -> "Stream ended by the server"; exception -> "Connection lost: {0}";
    `Task DisconnectAsync()` cancels the read loop, disposes the stream, logs "Disconnected". `string LastEventId` is kept across connects
    of the same session.
  - System line texts through `Strings` (EN and FR); reuse the M7-18 strings where the text is the same.

## Out of scope

The `HttpClient` adapter (M7-22), the view model (M7-47).

## Acceptance criteria

- [ ] Tests with a `FakeSseConnector` (in `Yaapic.TestDoubles`, a stream fed by the test): connect lines and states; events logged with
  label, data and details; `LastEventId` sent on the next connect; failure with status and body excerpt; end of stream; exception;
  disconnect stops the loop; dispose.
- [ ] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(core): add the SSE session`
