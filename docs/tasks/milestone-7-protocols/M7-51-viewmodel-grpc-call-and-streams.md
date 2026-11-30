# M7-51: ViewModel: gRPC call and streams

Status: done
Platform: any
Depends on: M7-50

## Goal

The second half of `GrpcSessionViewModel`: invoke, cancel, stream messages, and the unary response (ADR 0027, "Calls").

## Design decisions

- Read first: ADR 0027; M7-37 (`GrpcSession`, `GrpcCallResult`), M7-50; `ResponsePanelViewModel` (how status, time and size are formatted;
  reuse the formatters).
- `GrpcSessionViewModel` (continued):
  - `PrimaryCommand`: "Invoke" when idle, "Cancel" while calling (`Strings.GrpcInvoke`, `GrpcCancel`). Invoke: loads the schema first when
    `Schema` is null (stops on error); finds `MethodName` (`Strings.GrpcMethodNotFound(name)` "Method {0} was not found in the schema.");
    `editor.ResolveTargetAsync`; resolves `{{variables}}` in `Message`; deadline = `Settings.TimeoutSeconds` (null when 0);
    `GrpcSession.StartAsync`; an encode error goes to `ComposerError`.
  - Streaming: `CanSend` (client or bidi stream open), `SendCommand` (sends `Message` resolved), `EndStreamCommand`.
  - `ShowsLog` (server streaming, bidi) and `ShowsResponse` (unary, client streaming); `IsActive` while calling.
  - Result from `Completed`: `ResponseJson`, `StatusText` ("{name} ({code})"), `StatusIsOk`, `StatusDetail`, `TimeText`, `SizeText`,
    `ResponseHeaders` and `Trailers` (rows of key and value). A new invoke clears the previous result. The status line is also in `Log`.
- Strings (EN and FR): the ones above plus `grpc.endStream` "End stream", `grpc.status` "Status", `grpc.trailers` "Trailers",
  `grpc.headers` "Headers", `grpc.response` "Response".

## Out of scope

Views (M7-57, M7-64).

## Acceptance criteria

- [x] Tests with `FakeGrpcInvoker`: unary success fills the result; error status; auto schema load before the first invoke; method not found;
  server streaming fills `Log`; client streaming send and end stream; bidi; cancel; deadline from the settings; encode error in
  `ComposerError`; variables resolved in the message; the protocol picker disabled while calling.
- [x] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(viewmodels): invoke gRPC methods`
