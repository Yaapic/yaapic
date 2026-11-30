# M7-35: Core: well-known types in the JSON mapping

Status: todo
Platform: any
Depends on: M7-31, M7-33, M7-34

## Goal

The encoder and decoder use the special JSON forms of the protobuf well-known types (ADR 0027, "JSON mapping").

## Design decisions

- Read first: ADR 0027; the "ProtoJSON format" documentation (well-known types table); M7-31 (the embedded `.proto`s), M7-33, M7-34.
- `src/Yaapic.Core/Grpc/Json/WellKnownJson.cs` (internal), used by both directions when a field's message type (or the root type) has one of
  these full names:
  - `google.protobuf.Timestamp` (seconds 1, nanos 2): RFC 3339 in UTC with `Z`, 0, 3, 6 or 9 fraction digits as needed; input accepts any
    offset and converts to UTC; range 0001-01-01 to 9999-12-31.
  - `google.protobuf.Duration` (seconds 1, nanos 2): `"1.5s"`, `"-0.000000001s"`; same fraction rule; range +-315 576 000 000 s.
  - Wrappers (`DoubleValue`, `FloatValue`, `Int64Value`, `UInt64Value`, `Int32Value`, `UInt32Value`, `BoolValue`, `StringValue`,
    `BytesValue`; field `value` = 1): the JSON of the wrapped scalar (64-bit as strings).
  - `google.protobuf.Empty`: `{}`.
  - `google.protobuf.Struct` (map `fields` 1 of `Value`), `Value` (oneof `null_value` 1, `number_value` 2, `string_value` 3, `bool_value` 4,
    `struct_value` 5, `list_value` 6), `ListValue` (repeated `values` 1): plain JSON objects, values and arrays.
  - `google.protobuf.FieldMask` (repeated `paths` 1): comma-joined lowerCamelCase paths; input converted back to snake_case.
  - `google.protobuf.Any` (type_url 1, value 2): `{"@type": typeUrl, "value": base64}` both ways (ADR 0027: not the embedded form).
- Invalid input for these forms -> error with the JSON path ("$.created: expected an RFC 3339 timestamp").

## Out of scope

Embedding the message of an `Any` by its type URL.

## Acceptance criteria

- [ ] Tests in `Yaapic.Core.Tests/Grpc/Json/` with a schema loaded through `ProtoSchemaLoader` (in-memory reader) importing the well-known
  files: each type both ways with exact JSON and bytes (timestamps with 0/3/6/9 digits and an offset input, negative durations, every
  wrapper, nested `Struct`/`ListValue`/`null`, field masks, `Any`); invalid inputs give errors with paths; wrappers as repeated elements and
  map values.
- [ ] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(core): map protobuf well-known types to JSON`
