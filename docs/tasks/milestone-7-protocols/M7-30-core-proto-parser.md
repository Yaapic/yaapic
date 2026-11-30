# M7-30: Core: `.proto` parser

Status: todo
Platform: any
Depends on: M7-28, M7-29

## Goal

Parse one `.proto` file into a `ProtoFileDef` (ADR 0027, "`.proto` scope").

## Design decisions

- Read first: ADR 0027; the proto2 and proto3 language specifications ("Top Level definitions", "Message definition", "Enum definition",
  "Service definition", "Map field", "Oneof", "Reserved"); M7-28 (`ProtoFileDef` and friends), M7-29 (tokens, `ProtoParseException`).
- `src/Yaapic.Core/Grpc/Proto/ProtoParser.cs`: `ProtoParseResult Parse(string text, string fileName)` -> `ProtoParseResult(ProtoFileDef File,
  IReadOnlyList<string> Warnings)`; syntax errors throw `ProtoParseException` with the position of the offending token.
  - `syntax = "proto2" | "proto3";` (missing = proto2, as protoc); `edition = ...` -> error "Protobuf editions are not supported".
  - `package a.b;`, `import ["public"|"weak"] "path";` (adjacent string tokens concatenated), `option ...;` skipped (value may be a
    constant, a string, or an aggregate `{ ... }` with nested braces), empty statements `;`.
  - `message Name { ... }`: fields `[optional|repeated|required] type name = number [options];` (proto3 `optional` sets `Proto3Optional`
    and creates the synthetic oneof `_name` as protoc does); scalar type keywords map to `ProtoFieldType`; other type names keep `Type` null
    and `TypeName` as written; `map<K, V> name = n;` creates a nested map-entry message `NameEntry` (`key` = 1, `value` = 2, `IsMapEntry`)
    and a repeated field of that type; `oneof name { fields }`; nested `message` and `enum`; `reserved` (numbers, ranges, names) and
    `extensions` skipped; `option` skipped; field options `[json_name = "x", packed = true, default = ..., deprecated = true]`: `json_name`
    and `packed` kept, others ignored; `extend X { ... }` and `group` fields skipped with the warning "{file}:{line}: extend is not
    supported and was skipped" (resp. "group").
  - `enum Name { option allow_alias = true; A = 0; B = 1 [deprecated = true]; reserved ...; }` (negative values allowed).
  - `service Name { rpc M (stream? In) returns (stream? Out); | { option ...; } }`, `option` skipped.
  - Field numbers 1 to 536 870 911 checked ("Invalid field number {0}").

## Out of scope

Imports and type resolution across files (M7-31).

## Acceptance criteria

- [ ] Tests in `Yaapic.Core.Tests/Grpc/Proto/`: the `greet.proto` sample; a proto3 file using every scalar type, `repeated`, `optional`,
  `map<string, Inner>`, `oneof`, nested messages and enums, `reserved`, options with aggregate values, field options; a proto2 file with
  `required`, defaults and `extend` (warning); services with the four streaming combinations; `import public`; error positions for a missing
  `;`, a bad field number and editions.
- [ ] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(core): parse proto files`
