# M7-38: Core: gRPC server reflection client

Status: done
Platform: any
Depends on: M7-32, M7-37

## Goal

Load a server's schema through the gRPC server reflection protocol (ADR 0027, "Schema sources").

## Design decisions

- Read first: ADR 0027; `grpc/reflection/v1/reflection.proto`; M7-27 (writer/reader), M7-32 (`DescriptorDecoder`), M7-37 (`IGrpcInvoker`).
- `src/Yaapic.Core/Grpc/Reflection/GrpcReflectionClient.cs`, constructor `(IGrpcInvoker invoker)`:
  `Task<GrpcReflectionResult> LoadAsync(Uri address, IReadOnlyList<GrpcMetadataEntry> metadata, TimeSpan? deadline, CancellationToken ct)`
  -> `GrpcReflectionResult(ProtoSchema? Schema, string? Error)`.
  - One bidi call to `grpc.reflection.v1.ServerReflection/ServerReflectionInfo`; when its status is `UNIMPLEMENTED` before any answer,
    retry once with `grpc.reflection.v1alpha.ServerReflection/ServerReflectionInfo` (same messages).
  - Requests (`ServerReflectionRequest`): `file_by_filename` = 3, `file_containing_symbol` = 4, `list_services` = 7 (string). Responses
    (`ServerReflectionResponse`): `file_descriptor_response` = 4 (`FileDescriptorResponse.file_descriptor_proto` = 1, repeated bytes),
    `list_services_response` = 6 (`ListServiceResponse.service` = 1, `ServiceResponse.name` = 1), `error_response` = 7
    (`error_code` = 1, `error_message` = 2).
  - Sequence: `list_services`; for each service except `grpc.reflection.*`, `file_containing_symbol`; decode every returned descriptor
    (`DescriptorDecoder`), keep by file name; for each `Dependency` not known yet, `file_by_filename` (well-known files come from the server
    too); stop when nothing is missing; complete the request stream. One request at a time (send, read one answer). At most 500 files.
  - An `error_response` for a dependency -> error "The server could not send {0}: {message}"; a final non-OK status -> "Server reflection
    failed: {status name}: {detail}"; then `ProtoSchema.Build` (its errors joined).
- Strings (EN and FR) for the errors.

## Out of scope

Caching (the view model keeps the schema, M7-50).

## Acceptance criteria

- [x] Tests with `FakeGrpcInvoker` answering reflection requests from descriptor bytes written with `ProtoWireWriter` (helper from M7-32):
  services listed and resolved across two files with a dependency; reflection service filtered out; v1alpha fallback on `UNIMPLEMENTED`;
  error response; final error status; exact request bytes for the three request kinds.
- [x] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(core): load gRPC schemas through server reflection`
