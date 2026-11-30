# M7-34: Core: protobuf to JSON decoder

Status: todo
Platform: any
Depends on: M7-27, M7-28

## Goal

Decode protobuf bytes of a known message type into indented JSON for display (ADR 0027, "JSON mapping").

## Design decisions

- Read first: ADR 0027; the protobuf "ProtoJSON format" documentation; M7-27 (`ProtoWireReader`), M7-28.
- `src/Yaapic.Core/Grpc/Json/ProtoJsonDecoder.cs`: `ProtoDecodeResult Decode(ProtoMessage type, ReadOnlySpan<byte> bytes)` ->
  `ProtoDecodeResult(string? Json, string? Error)`; written with `Utf8JsonWriter` (indented, `JavaScriptEncoder.UnsafeRelaxedJsonEscaping`
  so non-ASCII text stays readable).
  - Read every field (last value wins for scalars, repeated values appended, both packed and unpacked forms accepted, sub-messages of the
    same field number merged as protobuf does), unknown field numbers skipped. A wire type that does not fit the field type -> error
    "Field {name}: unexpected wire type {0}".
  - Output, in field-number order, by `JsonName`: scalars with their values; 64-bit integers as JSON strings; `NaN`/`Infinity` as
    strings; bytes as standard base64; enums by value name (a number when unknown); repeated as arrays; maps as objects (keys as strings);
    messages as nested objects.
  - Defaults are emitted (ADR 0027): scalar fields not present on the wire with their default value, repeated as `[]`, maps as `{}`;
    message fields not present are omitted; for a oneof only the member present on the wire is written; proto3 `optional` fields not present
    are omitted.
  - Recursion depth limit 100 ("Message nested too deeply").
- Well-known types are added in M7-35.

## Out of scope

Encoding (M7-33), well-known types (M7-35).

## Acceptance criteria

- [ ] Tests in `Yaapic.Core.Tests/Grpc/Json/`: exact JSON for messages built from the hex of M7-33's tests (round trip encode then decode
  gives the same JSON for every case, with defaults added); unknown fields skipped; merged sub-messages; packed and unpacked input; unknown
  enum number; absent message omitted and absent scalar emitted as default; wrong wire type error; deep nesting error.
- [ ] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(core): decode protobuf messages to JSON`
