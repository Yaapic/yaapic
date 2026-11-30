# M7-12: Core: GraphQL body resolution

Status: todo
Platform: any
Depends on: M7-11

## Goal

A GraphQL body is sent as the standard JSON envelope, and invalid variables stop the send before anything goes out (ADR 0025,
"Sending", "Scripts").

## Design decisions

- Read first: ADR 0025; `src/Yaapic.Core/Http/RequestResolver.cs` (raw body branch, `Content-Type` handling), `RequestSender.cs`
  (where a failed `SendResult` is built), `src/Yaapic.Domain/Http/SendFailureKind.cs`, `src/Yaapic.Core/Scripting/` (the script request
  snapshot: how a raw body is exposed).
- `src/Yaapic.Core/Http/GraphQlBody.cs` (static): `GraphQlBuildResult Build(string query, string variables, string operationName)`:
  compact JSON written with `Utf8JsonWriter` (`query`; `variables` when the trimmed text is not empty: parsed with `JsonDocument` and
  written with `WriteTo`, it must be an object or `null`; `operationName` when not empty). `GraphQlBuildResult(string? Json, string? Error)`;
  error `Strings.GraphQlVariablesInvalid(detail)` ("GraphQL variables must be a JSON object: {0}"; detail = the `JsonException` message,
  or "found {kind}" for a non-object value).
- `RequestResolver`: for `BodyKind.GraphQl` with a method that allows a body, substitute variables in the query, the variables text and
  the operation name, then `GraphQlBody.Build`; `BodyText` = the JSON, `BodyContentType` = `application/json` unless a `Content-Type`
  header is set (same rule as raw bodies). On error, `ResolvedRequest` gets the new optional member `string? BodyError` (body text null).
- `SendFailureKind.InvalidBody` appended. `RequestSender` returns a failed result of that kind with `BodyError` as the message when it is
  set, before authentication and before the transport. Update every place that maps `SendFailureKind` to text (grep) with
  `Strings.SendFailureInvalidBody` ("The request body is not valid.") where a generic text is needed.
- Scripts: the script request snapshot exposes a GraphQL body like a raw JSON body whose text is the built JSON (built with the
  unresolved texts if the variables do not parse, so scripts still see something). A script that sets the body text turns it into a raw
  JSON body (existing raw behaviour).

## Out of scope

The editor (M7-44), schema introspection (M7-13).

## Acceptance criteria

- [ ] Tests in `Yaapic.Core.Tests/Http/`: `Build` with query only, with variables (object, `null`, whitespace), with operation name, exact
  JSON text; invalid JSON and an array as variables give the error; resolver substitutes `{{x}}` in query and variables and records
  unresolved names; `Content-Type` default and override; GET sends no body; `RequestSender` returns `InvalidBody` without calling the
  transport (fake); the script snapshot sees the JSON body.
- [ ] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(core): send GraphQL bodies`
