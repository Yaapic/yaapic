# M7-09: Core: session message log and payload formats

Status: done
Platform: any
Depends on: M7-01

## Goal

The in-memory message log every protocol session writes to, and the helpers that encode composer payloads and render received ones
(ADR 0024, "Message log", "Composer formats").

## Design decisions

- Read first: ADR 0024; `src/Yaapic.Core/Mocks/MockServerService.cs` (a bounded, thread-safe log with an event).
- `src/Yaapic.Core/Realtime/`:
  - `MessageDirection` enum: `Sent`, `Received`, `System`.
  - `SessionMessage(long Sequence, DateTimeOffset At, MessageDirection Direction, string Label, string? Text, byte[]? Binary, int Size,
    bool Truncated, IReadOnlyList<KeyValueEntry> Details)`: exactly one of `Text`/`Binary` is set (`System` lines always text);
    `Size` is the original size in bytes; `Details` holds extra name/value pairs (SSE id, MQTT QoS and retain, gRPC status...).
  - `MessageLog` (thread-safe, `lock`): constructor `(TimeProvider time, int capacity = 5000, int maxPayloadBytes = 1_048_576)`;
    `SessionMessage AddText(MessageDirection d, string label, string text, IReadOnlyList<KeyValueEntry>? details = null)`,
    `AddBinary(MessageDirection d, string label, ReadOnlyMemory<byte> data, details)`, `AddSystem(string text)`; payloads over the cap
    are cut (text at a UTF-8 character boundary) and `Truncated` set; `IReadOnlyList<SessionMessage> Snapshot()`; `int Dropped` (count
    removed by the capacity); `Clear()` (resets `Dropped`, keeps the sequence counter); event `Changed` (`MessageLogChangedEventArgs`:
    `Added` message or `Cleared`), raised outside the lock.
  - `SessionState` enum: `Disconnected`, `Connecting`, `Connected`, `Disconnecting` (shared by every session).
  - `RealtimeConnectException(string message, int? httpStatus = null, string? bodyExcerpt = null)` (`Exception`, properties
    `HttpStatus` and `BodyExcerpt`): what connectors throw when a connect fails.
  - `PayloadCodec` (static): `PayloadEncodeResult Encode(string text, MessageFormat format)` -> `Text` (send as text), `Json` (must parse
    with `JsonDocument`, else error "The message is not valid JSON: {0}"; sent as the text as typed), `Base64` (must decode, else
    "The message is not valid Base64."; result is bytes). `PayloadEncodeResult(string? Text, byte[]? Binary, string? Error)`.
    `string Pretty(string text)` (indented JSON when it parses, else the text); `string HexDump(ReadOnlySpan<byte> data, int maxBytes
    = 4096)` (16 bytes per line: offset `x8`, hex pairs, ASCII with `.` for non-printable); `bool TryDecodeUtf8(ReadOnlySpan<byte>,
    out string)` (strict, throws nothing).
- Strings (EN and FR): the two errors.

## Out of scope

Sessions and the view model (M7-41).

## Acceptance criteria

- [x] Tests in `Yaapic.Core.Tests/Realtime/`: sequence numbers; capacity drops the oldest and counts them; truncation of text (multi-byte
  character not split) and binary; `Clear`; `Changed` raised for add and clear; concurrent adds from 8 threads keep a consistent
  count; `Encode` for the three formats and both errors; `Pretty`; `HexDump` exact text for 20 bytes; strict UTF-8 decoding.
- [x] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(core): add the session message log`
