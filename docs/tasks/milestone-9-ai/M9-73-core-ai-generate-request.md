# M9-73: Core: generate a request (with the local cURL short-cut)

Status: done
Platform: any
Depends on: M9-72

## Goal

The "New request from description..." feature in Core: a pasted cURL command becomes a request locally with no AI call; any other text
is prepared for the provider (ADR 0035, "Features", "Pasted cURL short-cut").

## Design decisions

- Read first: ADR 0035; `src/Yaapic.Core/Import/Curl/CurlImporter.cs` and `CurlTokenizer.cs` (what they accept, how a result and its
  report look), M9-67, M9-68.
- `src/Yaapic.Core/Ai/AiRequestGenerator.cs`, constructor `(AiContextBuilder context)`:
  - `bool TryLocal(string text, out HttpRequestDefinition? request, out IReadOnlyList<string> notes)`: when the trimmed text starts with
    `curl ` (or `curl.exe `) and `CurlImporter` yields exactly one request, return it (new id, name from the importer or "Request from
    cURL") and the importer's report lines as notes; anything else returns false (no partial result).
  - `IReadOnlyList<AiContextPart> Parts(string text, IEnumerable<string> variableNames)`: `ForUserText(text)` and
    `ForVariables(names)`; task `AiTask.GenerateRequest`.
- Length guard: text over 200 000 characters is refused with "The text is too long to send (over 200 000 characters)." (localised).

## Out of scope

The dialog (M9-79, M9-84, M9-87).

## Acceptance criteria

- [x] Tests: a cURL command with headers and a JSON body gives the same request as `CurlImporter`; two commands, broken quoting and
  non-cURL text return false; parts contain the redacted user text (a JWT inside it is masked) and variable names only; the length
  guard.
- [x] Strings EN and FR; architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(core): generate requests from text, cURL locally`
