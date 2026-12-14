# M9-67: Core: AI context builder

Status: done
Platform: any
Depends on: M9-66

## Goal

`AiContextBuilder`, which turns the active request, its last response, failure, tests, a script or a folder into redacted, minimal text
parts (ADR 0036, "What is sent").

## Design decisions

- Read first: ADR 0036; `HttpRequestDefinition`, `RequestBody` (kinds, form-data file parts), `SendResult`, `HttpResponseData`, the
  test result record of M3, `FolderDefinition`; `PayloadCodec.TryDecodeUtf8` (M7-09) for the body excerpt.
- `src/Yaapic.Core/Ai/`:
  - `AiContextKind` enum: `Request`, `Response`, `Failure`, `Tests`, `Script`, `Folder`, `Variables`, `UserText`.
  - `AiContextPart(AiContextKind Kind, string Title, string Text, int Redactions)`.
  - `AiContextBuilder`, constructor `(AiRedactor redactor)`, methods each returning one part:
    `ForRequest(HttpRequestDefinition)`: a stable plain-text rendering (`Name:`, `Protocol:`, `Method:`, `URL:`, `Query:` lines,
    `Headers:` lines `name: value` (disabled rows prefixed `# `), `Auth: <kind>` plus its redacted fields, `Body (<kind>):` and the
    body (form fields as pairs; file parts `[file: {name}]`), `Pre-request script (<language>):`, `Post-response script (<language>):`,
    `Settings:` timeout, redirects, HTTP version). Templates `{{...}}` kept verbatim. Protocol options (M7) as their option pairs.
    `ForResponse(HttpResponseData, int excerptBytes)`: `Status: 200 OK`, `Time: {ms} ms`, headers (redacted), body excerpt
    (UTF-8 cut at a character boundary; `[truncated, {n} bytes total]`; binary `[binary body, {n} bytes]`; 0 bytes setting: no body).
    `ForFailure(SendFailure)`, `ForTests(IReadOnlyList<TestResult>)` (`PASS`/`FAIL name: message`), `ForScript(ScriptBlock, phase)`,
    `ForFolder(FolderDefinition, IReadOnlyList<HttpRequestDefinition> children)` (name, description, child `METHOD URL name` lines only),
    `ForVariables(IEnumerable<string> names)` (sorted, distinct, names only), `ForUserText(string)` (redacted text only).
  - Every text goes through `AiRedactor`; `Redactions` is the count.
- Titles are localised (`Strings`): "Active request: {0}", "Response", "Send error", "Test results", "Script", "Folder: {0}",
  "Variable names", "Your text".

## Out of scope

Prompts (M9-68).

## Acceptance criteria

- [x] Tests: exact rendering of a full request (snapshot string in the test); resolved values never appear (the builder never receives a
  resolver; a test asserts the `{{host}}` template is kept); excerpt cut on a multi-byte character; binary body; 0-byte excerpt; folder
  part lists names and URLs but no bodies; variables part has no values; redaction counts summed.
- [x] Strings EN and FR; architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(core): build the redacted AI context`
