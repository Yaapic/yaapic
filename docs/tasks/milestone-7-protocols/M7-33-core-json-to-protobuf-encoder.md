# M7-33: Core: JSON to protobuf encoder

Status: todo
Platform: any
Depends on: M7-27, M7-28

## Goal

Encode a JSON message typed by the user into protobuf bytes for a given message type (ADR 0027, "JSON mapping", "Wire").

## Design decisions

- Read first: ADR 0027; the protobuf "ProtoJSON format" documentation; M7-27 (`ProtoWireWriter`), M7-28 (`ProtoMessage`, `ProtoField`).
- `src/Yaapic.Core/Grpc/Json/ProtoJsonEncoder.cs`: `ProtoEncodeResult Encode(ProtoMessage type, string json)` ->
  `ProtoEncodeResult(byte[]? Bytes, string? Error)`. Blank text = empty message. Parsed with `JsonDocument` (comments and trailing commas
  allowed, max depth 100).
  - The root must be an object. Members matched by `ProtoMessage.FieldByName` (json name or proto name); an unknown member -> error
    `"Unknown field {path}"`; a JSON `null` member = field absent.
  - Fields are written in field-number order. Proto3 fields without presence (not `optional`, not in a oneof, not a message) whose value is
    the default (0, false, "", empty bytes, first enum value 0) are not written; proto2 fields and fields with presence are written when the
    member is there. Two members of the same oneof -> error "Fields {a} and {b} are in the same oneof".
  - Scalars: `int32`/`sint32`/`sfixed32`/`uint32`/`fixed32` accept JSON numbers or numeric strings with no fraction, range-checked;
    64-bit types the same with 64-bit ranges (strings recommended); `float`/`double` accept numbers and the strings `"NaN"`, `"Infinity"`,
    `"-Infinity"` (float range-checked); `bool` accepts `true`/`false` only; `string` accepts strings; `bytes` accepts standard or URL-safe
    base64 with or without padding; enums accept the value name or an integer.
  - Repeated: a JSON array; packed fields are written packed (one length-delimited block), others one tag per element. Maps: a JSON object;
    keys converted to the key type (bool keys `"true"`/`"false"`, integer keys parsed), each entry a nested message with key 1 and value 2.
    Messages: nested objects, encoded recursively (`BeginLengthDelimited`). `Group` fields -> error "Group fields are not supported".
  - Errors give a JSON path (`$.items[2].id`) and the expected type: `"$.age: expected int32, found \"x\""`.
- Well-known types are added in M7-35 (until then they are plain messages).

## Out of scope

Decoding (M7-34), well-known types (M7-35).

## Acceptance criteria

- [ ] Tests in `Yaapic.Core.Tests/Grpc/Json/` against expected bytes (hex) for: every scalar type including negative and 64-bit string
  values, defaults skipped in proto3 and kept for `optional`, proto2 written, enums by name and number, nested messages, repeated packed and
  unpacked, maps with string, int and bool keys, oneof; errors with paths: unknown field, type mismatch, int32 overflow, bad base64,
  unknown enum name, two oneof members, root not an object.
- [ ] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(core): encode JSON messages to protobuf`
