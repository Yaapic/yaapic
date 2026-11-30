# M7-39: Infrastructure: Grpc.Net.Client invoker

Status: todo
Platform: any
Depends on: M7-02, M7-19, M7-37

## Goal

`IGrpcInvoker` over `Grpc.Net.Client` with byte-array marshallers (ADR 0003, ADR 0027 "Transport").

## Design decisions

- Read first: `docs/spikes/m7-protocols.md` (version and notes; **if the spike rejected Grpc.Net.Client, stop: this card is `blocked`
  until replacement cards exist**), ADRs 0003 and 0027, M7-37 (port), M7-19 (`RealtimeHandlerFactory`), `docs/dependencies.md`.
- Add `Grpc.Net.Client` (pinned from the spike) to `Directory.Packages.props` and `Yaapic.Infrastructure.csproj`; list it in
  `docs/dependencies.md`.
- `src/Yaapic.Infrastructure/Grpc/GrpcNetInvoker.cs`, constructor `(IClientCertificateProvider certificates)`:
  - Per call: a `SocketsHttpHandler` from `RealtimeHandlerFactory` (client certificate for the address, `EnableMultipleHttp2Connections`),
    `GrpcChannel.ForAddress(address, new GrpcChannelOptions { HttpHandler = handler, DisposeHttpClient = true, MaxSendMessageSize =
    16 MiB, MaxReceiveMessageSize = 16 MiB })`, owned and disposed by the call.
  - `Method<byte[], byte[]>` with `Marshallers.Create(static b => b, static b => b)`, `MethodType` from `MethodKind`, service = the full
    service name, name = the method name.
  - `CallOptions(headers: Metadata (text entries with `Add(key, string)`, binary with `Add(key, byte[])`), deadline: now + deadline in UTC,
    cancellationToken)`.
  - Unary: the first `WriteAsync` starts `AsyncUnaryCall`; server streaming: the first `WriteAsync` starts `AsyncServerStreamingCall`;
    client streaming and bidi start at `StartAsync` and write through `RequestStream`.
  - `ReadAsync` maps the response(s); an `RpcException` is caught: `Status` from it (`StatusCode`, `Detail`), `Trailers` from it, and null
    returned. After the end, `Status` and `Trailers` from `GetStatus()`/`GetTrailers()`. `ResponseHeadersAsync` from the call (empty on
    error). Connection failures surface as `UNAVAILABLE` through `RpcException`.
  - `DisposeAsync` disposes the call and the channel.

## Out of scope

The session (M7-37), composition (M7-52).

## Acceptance criteria

- [ ] Tests in `Yaapic.Infrastructure.Tests/Grpc/` against a Kestrel test server on a free loopback port (test-only references:
  `Microsoft.AspNetCore.App` framework reference, `Grpc.AspNetCore`, `Grpc.Tools` with a test `.proto` compiled for the server only): unary,
  server streaming, client streaming and bidi with bytes encoded by `ProtoJsonEncoder`; metadata text and `-bin` received by the server;
  error status and trailers; deadline exceeded; cancel; connection refused gives `UNAVAILABLE`; AOT publish of `Yaapic.App.WinUI` still 0
  IL2xxx/IL3xxx warnings.
- [ ] Architecture tests green, 0 warnings, XML docs, all tests green; no port left open.

## Suggested commit message

`feat(infrastructure): call gRPC methods with Grpc.Net.Client`
