# M7-36: Core: example message generator

Status: todo
Platform: any
Depends on: M7-35

## Goal

Fill the gRPC composer with an example JSON object of the method's input type (ADR 0027, "Example message").

## Design decisions

- Read first: ADR 0027; M7-28 (model), M7-35 (well-known JSON forms).
- `src/Yaapic.Core/Grpc/Json/ProtoExampleGenerator.cs`: `string Generate(ProtoMessage type)` -> indented JSON (`Utf8JsonWriter`), fields in
  field-number order by json name:
  - strings `""`, bytes `""`, bools `false`, 32-bit numbers `0`, 64-bit numbers `"0"`, floats `0`, enums the name of their first value;
  - message fields recursively, depth limit 3 (the root is depth 0; a message at depth 3 is written `{}`), a message type already on the
    current path also written `{}` (recursion);
  - repeated fields: an array with one example element; maps: `{"key": <value example>}` (`"0"` for integer keys, `"false"` for bool);
  - of a oneof, only the first member in field-number order; proto3 `optional` fields are included;
  - well-known types: `Timestamp` `"1970-01-01T00:00:00Z"`, `Duration` `"0s"`, wrappers their scalar example, `Empty` `{}`, `Struct` `{}`,
    `Value` `null`, `ListValue` `[]`, `FieldMask` `""`, `Any` `{"@type": "", "value": ""}`.
- The output encodes without error with `ProtoJsonEncoder` for any schema (property tested on the test schemas).

## Out of scope

The view model button (M7-50).

## Acceptance criteria

- [ ] Tests in `Yaapic.Core.Tests/Grpc/Json/`: exact JSON for a message with every scalar, an enum, a nested message, a recursive message, a
  repeated field, a map, a oneof and well-known types; depth limit; every generated example encodes without error.
- [ ] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(core): generate example gRPC messages`
