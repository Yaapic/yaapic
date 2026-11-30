# M7-22: Infrastructure: SSE connector

Status: done
Platform: any
Depends on: M7-19, M7-21

## Goal

`ISseConnector` over `HttpClient` (ADR 0026, "SSE").

## Design decisions

- Read first: ADR 0026; M7-21 (port); M7-19 (handler per connection with the client certificate; reuse its private helper by moving it
  to an internal `RealtimeHandlerFactory` in `src/Yaapic.Infrastructure/Realtime/`).
- `src/Yaapic.Infrastructure/Realtime/HttpClientSseConnector.cs`, constructor `(IClientCertificateProvider certificates)`:
  - One `SocketsHttpHandler` (from `RealtimeHandlerFactory`) and one `HttpClient` per stream, `Timeout = InfiniteTimeSpan`, owned by the
    returned stream.
  - GET with the request headers plus `Accept: text/event-stream` and `Cache-Control: no-cache` unless the user set them, and
    `Last-Event-ID` when not empty; `HttpCompletionOption.ResponseHeadersRead` with a token cancelled after `ConnectTimeout` (the body
    read is not limited).
  - A status outside 200-299, or a media type other than `text/event-stream` -> read up to 4 KiB of the body (UTF-8, lossy) and throw
    `RealtimeConnectException("Server answered {status} {reason}", status, excerpt)`; network errors and the timeout -> 
    `RealtimeConnectException` with the message ("Timed out after {0} s").
  - The stream's `Body` is the response content stream; `DisposeAsync` disposes the response, the client and the handler.

## Out of scope

The session (M7-21).

## Acceptance criteria

- [x] Tests in `Yaapic.Infrastructure.Tests/Realtime/` against a loopback `HttpListener` that writes `text/event-stream` chunks with flushes
  and pauses: events arrive before the response ends (read through `SseReader`); headers `Accept`, `Cache-Control`, a custom header and
  `Last-Event-ID` reach the server; a 404 with a body gives the status and excerpt; a `text/plain` answer is refused; connect timeout on a
  listener that never answers; disposing closes the server side connection.
- [x] Architecture tests green, 0 warnings, XML docs, all tests green; no port left open.

## Suggested commit message

`feat(infrastructure): open server-sent event streams`
