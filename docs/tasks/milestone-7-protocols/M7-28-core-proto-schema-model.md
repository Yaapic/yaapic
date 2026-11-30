# M7-28: Core: protobuf schema model and type resolution

Status: done
Platform: any
Depends on: M7-05

## Goal

The in-memory schema that both the `.proto` parser and server reflection produce, with protobuf's type-name resolution (ADR 0027,
"Layers").

## Design decisions

- Read first: ADR 0027; the protobuf language guide, "Packages and Name Resolution"; `descriptor.proto` (field types and labels).
- `src/Yaapic.Core/Grpc/Schema/`:
  - `ProtoFieldType` enum, the 18 descriptor types: `Double`, `Float`, `Int64`, `UInt64`, `Int32`, `Fixed64`, `Fixed32`, `Bool`, `String`,
    `Group`, `Message`, `Bytes`, `UInt32`, `Enum`, `SFixed32`, `SFixed64`, `SInt32`, `SInt64`.
  - Unresolved file shapes (what the parser and the descriptor decoder build): `ProtoFileDef(string Name, string Package, string Syntax,
    IReadOnlyList<string> Dependencies, IReadOnlyList<ProtoMessageDef> Messages, IReadOnlyList<ProtoEnumDef> Enums,
    IReadOnlyList<ProtoServiceDef> Services)`; `ProtoMessageDef(string Name, IReadOnlyList<ProtoFieldDef> Fields,
    IReadOnlyList<ProtoMessageDef> Nested, IReadOnlyList<ProtoEnumDef> Enums, IReadOnlyList<string> Oneofs, bool IsMapEntry)`;
    `ProtoFieldDef(string Name, int Number, bool Repeated, ProtoFieldType? Type, string? TypeName, int? OneofIndex, string? JsonName,
    bool? Packed, bool Proto3Optional)` (`Type` null and `TypeName` set when the parser does not know yet whether the name is a message or
    an enum); `ProtoEnumDef(string Name, IReadOnlyList<(string Name, int Number)> Values)`; `ProtoServiceDef(string Name,
    IReadOnlyList<ProtoMethodDef> Methods)`; `ProtoMethodDef(string Name, string InputType, string OutputType, bool ClientStreaming,
    bool ServerStreaming)`.
  - Resolved model (immutable after `ProtoSchema.Build`): `ProtoSchema` with `IReadOnlyList<ProtoService> Services`,
    `ProtoMessage? FindMessage(string fullName)`, `ProtoEnum? FindEnum(string fullName)`, `ProtoMethod? FindMethod(string
    "pkg.Service/Method")`; `ProtoMessage(string FullName, IReadOnlyList<ProtoField> Fields, bool IsMapEntry)` with
    `FieldByNumber`, `FieldByName` (proto name or json name); `ProtoField(string Name, string JsonName, int Number, ProtoFieldType Type,
    bool Repeated, bool Packed, ProtoMessage? MessageType, ProtoEnum? EnumType, int? OneofIndex, string? OneofName)` plus `bool IsMap`,
    `ProtoField MapKey`, `ProtoField MapValue`; `ProtoEnum(string FullName, IReadOnlyList<(string Name, int Number)> Values)`;
    `ProtoService(string FullName, IReadOnlyList<ProtoMethod> Methods)`; `ProtoMethod(string Name, string FullName, ProtoMessage Input,
    ProtoMessage Output, bool ClientStreaming, bool ServerStreaming)` with `MethodKind` (`Unary`, `ServerStreaming`, `ClientStreaming`,
    `Bidi`).
  - `ProtoSchema.Build(IReadOnlyList<ProtoFileDef> files)` -> `(ProtoSchema? Schema, IReadOnlyList<string> Errors)`: registers every type
    by full name (`package.Outer.Inner`), resolves `TypeName`s with protobuf scoping (a leading `.` is fully qualified; otherwise search
    from the innermost scope outwards, first match of the first name component wins, then the rest must match), sets `Type` to `Message`
    or `Enum`, computes `JsonName` (the given one, else lowerCamelCase of the proto name: underscores removed and the next letter
    upper-cased), `Packed` (given, else true for repeated scalar numeric fields when the file syntax is `proto3`), map fields (a repeated
    field whose message type `IsMapEntry`). Messages may reference each other recursively (two passes: create, then link). Duplicate full
    names and unknown type names are errors ("Unknown type {0} in {1}"); errors do not throw.

## Out of scope

Parsing (M7-29 to M7-31), descriptors (M7-32).

## Acceptance criteria

- [x] Tests in `Yaapic.Core.Tests/Grpc/Schema/` building defs by hand: full names with and without package; relative, nested and
  fully-qualified resolution including the scoping example of the language guide; recursive messages; map fields; json names; packed
  defaults for proto2 and proto3; oneof names; method kinds and `FindMethod`; unknown type and duplicate errors.
- [x] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(core): add the protobuf schema model`
