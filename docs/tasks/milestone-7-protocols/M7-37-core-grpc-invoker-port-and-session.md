# M7-37: Core: gRPC invoker port and call session

Status: todo
Platform: any
Depends on: M7-08, M7-09, M7-35

## Goal

The byte-level call port and the session that runs one call of any kind: encode, send, read, decode, log, final status (ADR 0027,
"Calls").

## Design decisions

- Read first: ADR 0027; M7-08 (`ProtocolTarget`), M7-09 (`MessageLog`), M7-28 (`ProtoMethod`), M7-33/M7-34 (codec).
- `src/Yaapic.Core/Grpc/Calls/`:
  - `GrpcMetadataEntry(string Key, string? Text, byte[]? Binary)`. `GrpcMetadata.From(IReadOnlyList<KeyValueEntry> headers, out
    IReadOnlyList<string> skipped)`: enabled entries, keys lower-cased; keys ending `-bin` have their value base64-decoded (invalid base64:
    skipped); `content-type`, `te`, `user-agent`, keys starting `grpc-` or `:` are skipped (returned in `skipped`).
  - `GrpcStatus(int Code, string Detail)` with `string Name` from a table of the 17 codes (`OK` 0 ... `UNAUTHENTICATED` 16; unknown
    numbers `CODE_{n}`).
  - `GrpcCallTarget(Uri Address, string ServiceFullName, string MethodName, MethodKind Kind, IReadOnlyList<GrpcMetadataEntry> Metadata,
    TimeSpan? Deadline)`.
  - `IGrpcInvoker`: `Task<IGrpcCall> StartAsync(GrpcCallTarget target, CancellationToken ct)`.
    `IGrpcCall : IAsyncDisposable`: `Task WriteAsync(byte[] message, CancellationToken ct)`, `Task CompleteAsync()` (end of the request
    stream), `Task<byte[]?> ReadAsync(CancellationToken ct)` (next response; null at the end **and** on an RPC error: it never throws for
    a gRPC status), `Task<IReadOnlyList<KeyValueEntry>> ResponseHeadersAsync()`, `GrpcStatus Status` and
    `IReadOnlyList<KeyValueEntry> Trailers` (valid after `ReadAsync` returned null). For unary and server-streaming calls the first
    `WriteAsync` carries the only request message.
  - `GrpcCallResult(GrpcStatus Status, IReadOnlyList<KeyValueEntry> Headers, IReadOnlyList<KeyValueEntry> Trailers, TimeSpan Duration,
    string? ResponseJson, long ResponseBytes)` (`ResponseJson` for unary and client-streaming calls).
  - `GrpcSession : IAsyncDisposable`, constructor `(IGrpcInvoker invoker, MessageLog log, TimeProvider time)`; `bool IsCalling`,
    `bool CanSend` (client or bidi stream open), events `StateChanged` and `Completed` (`GrpcCallResult`):
    - `Task<string?> StartAsync(ProtocolTarget target, ProtoMethod method, string messageJson, TimeSpan? deadline, CancellationToken ct)`
      (`deadline` is null when the request timeout is 0; the caller decides, ADR 0027); metadata from `GrpcMetadata.From(target.Headers)`;
      encode with `ProtoJsonEncoder` (an error is returned, nothing started); log skipped metadata keys and unresolved names; start; for
      unary/server streaming write and complete; for client/bidi write the first message unless blank. Each sent message is logged `Sent`
      with label `#n`. A read loop decodes responses (`ProtoJsonDecoder`), logs them `Received` `#n` (streaming kinds), and at the end raises
      `Completed` and logs "Status {name} ({code}){: detail}" and "Finished in {0} ms".
    - `Task<string?> SendAsync(string messageJson, CancellationToken ct)` (only when `CanSend`), `Task EndStreamAsync()`,
      `Task CancelAsync()` (cancels; the status becomes `CANCELLED`).
- Strings (EN and FR) for the lines.

## Out of scope

Reflection (M7-38), the `Grpc.Net.Client` adapter (M7-39), the view model (M7-51).

## Acceptance criteria

- [ ] Tests in `Yaapic.Core.Tests/Grpc/Calls/` with a `FakeGrpcInvoker` (in `Yaapic.TestDoubles`, scripted responses and status): metadata
  mapping (lower-case, `-bin`, skipped keys); status names; unary success (result JSON, headers, trailers, duration with a manual
  `TimeProvider`); unary error status; server streaming logs each response then the status; client streaming sends several messages then
  `EndStreamAsync` gives the result; bidi interleaving; encode error returned; cancel gives `CANCELLED`; deadline passed through.
- [ ] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(core): add the gRPC call session`
