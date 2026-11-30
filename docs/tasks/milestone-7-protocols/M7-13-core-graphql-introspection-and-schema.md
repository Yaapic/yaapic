# M7-13: Core: GraphQL introspection and schema model

Status: done
Platform: any
Depends on: M7-03

## Goal

The introspection query and a schema model read from its JSON answer, for the schema explorer (ADR 0025, "Schema explorer").

## Design decisions

- Read first: ADR 0025; the GraphQL specification section "Schema Introspection"; `src/Yaapic.Core/Import/DataNode*.cs` (JSON reading
  helpers already in Core; `JsonDocument` directly is fine too).
- `src/Yaapic.Core/GraphQl/`:
  - `GraphQlIntrospection.Query` (`const string`): the standard introspection query (`__schema { queryType { name } mutationType { name }
    subscriptionType { name } types { ...FullType } }` with `FullType`, `InputValue` and `TypeRef` fragments; `TypeRef` nests `ofType`
    7 levels). No directives (not shown).
  - Model: `GraphQlSchema(string? QueryType, string? MutationType, string? SubscriptionType, IReadOnlyList<GraphQlType> Types)` with
    `GraphQlType? Find(string name)`; `GraphQlType(string Kind, string Name, string? Description, IReadOnlyList<GraphQlField> Fields,
    IReadOnlyList<GraphQlInputValue> InputFields, IReadOnlyList<GraphQlEnumValue> EnumValues, IReadOnlyList<string> Interfaces,
    IReadOnlyList<string> PossibleTypes)`; `GraphQlField(string Name, string? Description, IReadOnlyList<GraphQlInputValue> Args,
    GraphQlTypeRef Type, bool IsDeprecated, string? DeprecationReason)`; `GraphQlInputValue(string Name, string? Description,
    GraphQlTypeRef Type, string? DefaultValue)`; `GraphQlEnumValue(string Name, string? Description, bool IsDeprecated)`;
    `GraphQlTypeRef(string Kind, string? Name, GraphQlTypeRef? OfType)` with `string Display()` (`[User!]!` style) and `string NamedType()`.
  - `GraphQlSchemaReader.Read(string json)` -> `GraphQlSchemaReadResult(GraphQlSchema? Schema, string? Error)`: accepts
    `{"data":{"__schema":...}}`; `errors` without `data` -> the first error `message`; invalid JSON or a missing `__schema` -> an error
    text (`Strings.GraphQlSchemaInvalid`, "The answer is not a GraphQL introspection result."). Types whose name starts with `__` are
    dropped. Types sorted by name (ordinal).
- Strings (EN and FR): the one above.

## Out of scope

Sending the query and the view model (M7-45).

## Acceptance criteria

- [x] Tests in `Yaapic.Core.Tests/GraphQl/` with a fixture introspection result (a small schema: `Query`, `Mutation`, an object, an input,
  an enum, an interface and a union, non-null and list wrappers, deprecated fields, default values): every member read; `Display()` for
  `String`, `String!`, `[Int]`, `[User!]!`; `__` types removed; `errors` answer; invalid JSON; the query constant parses as text (contains
  `__schema` and 7 `ofType` levels).
- [x] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(core): read GraphQL introspection results`
