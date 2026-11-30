# M7-32: Core: file descriptor decoding

Status: todo
Platform: any
Depends on: M7-27, M7-28, M7-31

## Goal

Decode serialized `FileDescriptorProto` bytes (what server reflection returns) into `ProtoFileDef`, without `Google.Protobuf`
(ADR 0027, "Schema sources").

## Design decisions

- Read first: ADR 0027; `google/protobuf/descriptor.proto`; M7-27 (`ProtoWireReader`), M7-28 (defs).
- `src/Yaapic.Core/Grpc/Schema/DescriptorDecoder.cs`: `ProtoFileDef Decode(ReadOnlySpan<byte> fileDescriptorProto)`; unknown fields
  skipped; malformed input throws `ProtoWireException`. Fields read (number: meaning):
  - `FileDescriptorProto`: 1 name, 2 package, 3 dependency (repeated), 4 message_type, 5 enum_type, 6 service, 12 syntax (empty = proto2).
  - `DescriptorProto`: 1 name, 2 field, 3 nested_type, 4 enum_type, 7 options (`MessageOptions` 7 map_entry), 8 oneof_decl
    (`OneofDescriptorProto` 1 name).
  - `FieldDescriptorProto`: 1 name, 3 number, 4 label (3 = repeated), 5 type (1 to 18 = `ProtoFieldType` in descriptor order), 6
    type_name (fully qualified with a leading `.`), 9 oneof_index, 10 json_name, 8 options (`FieldOptions` 2 packed), 17 proto3_optional.
  - `EnumDescriptorProto`: 1 name, 2 value (`EnumValueDescriptorProto` 1 name, 2 number, int32 as varint).
  - `ServiceDescriptorProto`: 1 name, 2 method (`MethodDescriptorProto` 1 name, 2 input_type, 3 output_type, 5 client_streaming,
    6 server_streaming).
- Types 10 (`Group`) are kept as `Group` (the encoder refuses them, the decoder skips them).

## Out of scope

The reflection protocol (M7-38).

## Acceptance criteria

- [ ] Tests in `Yaapic.Core.Tests/Grpc/Schema/` with descriptor bytes for a test `.proto` written by a test helper with `ProtoWireWriter`
  (field by field, following `descriptor.proto`; no `protoc` needed): every member decoded;
  `ProtoSchema.Build` over the decoded files equals (field by field) the schema built from the same `.proto` through `ProtoSchemaLoader`;
  truncated bytes throw.
- [ ] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(core): decode protobuf file descriptors`
