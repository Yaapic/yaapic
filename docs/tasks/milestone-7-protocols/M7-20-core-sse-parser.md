# M7-20: Core: Server-Sent Events parser

Status: done
Platform: any
Depends on: M7-04

## Goal

Read an event stream into events, following the WHATWG rules (ADR 0026, "SSE").

## Design decisions

- Read first: ADR 0026; the WHATWG HTML specification, "Server-sent events", section "Parsing an event stream" and "Interpreting an event
  stream".
- `src/Yaapic.Core/Realtime/Sse/`:
  - `SseEvent(string Type, string Data, string LastEventId, int? Retry, bool Truncated)`.
  - `SseReader`, constructor `(int maxDataBytes = 1_048_576)`; `string LastEventId` (starts empty, can be set before reading);
    `IAsyncEnumerable<SseEvent> ReadAsync(Stream stream, CancellationToken ct)`:
    UTF-8 decoding with a leading BOM skipped once; lines end at CR, LF or CRLF (a CR at the end of a read buffer waits for the next
    byte); a line starting with `:` is a comment; `field:value` with one leading space of the value removed; a line without `:` is a
    field with an empty value. `data` appends the value plus `\n`; `event` sets the type; `id` sets the last event id unless the value
    contains U+0000; `retry` with only ASCII digits sets `Retry`; other fields ignored. A blank line dispatches: when the data buffer is
    empty nothing is dispatched (type reset); otherwise the trailing `\n` is removed, the type defaults to `message`, and the event is
    yielded. Data over `maxDataBytes` (UTF-8) is cut, the rest of that event's data ignored, `Truncated` set. A line longer than
    `maxDataBytes` is cut the same way (no unbounded buffer). The end of the stream drops an undispatched event (spec).

## Out of scope

The connector and session (M7-21, M7-22).

## Acceptance criteria

- [x] Tests in `Yaapic.Core.Tests/Realtime/Sse/` (a `MemoryStream` and a stream returning one byte per read): the spec examples (multi-line
  data, `event`, `id`, comments, a field without colon, `data:` with and without the space), CRLF, lone CR, CR split across reads, BOM,
  retry digits and non-digits, id with U+0000 ignored, blank event not dispatched, last id carried to later events, undispatched event at
  end dropped, truncation of a huge event and a huge line, cancellation.
- [x] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(core): parse server-sent events`
