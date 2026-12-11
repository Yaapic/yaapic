# M9-69: Core: AI answer parsing into proposals

Status: done
Platform: any
Depends on: M9-62

## Goal

`AiProposalParser`, which splits a completed answer into text segments and proposals (ADR 0035, "Proposals and review").

## Design decisions

- Read first: ADR 0035; `HttpRequestDefinition`, `KeyValueEntry`, `RequestBody`, `RequestAuth`, `ScriptSet`/`ScriptBlock`,
  `ScriptLanguage`; `src/Yaapic.Core/Scripting/ScriptConverter.cs` (Postman `pm.*` to `yaapic.*`, its warnings).
- `src/Yaapic.Core/Ai/`:
  - `AiAnswerSegment` abstract record: `AiTextSegment(string Text)`, `AiCodeSegment(string Language, string Code)` (a fenced block that
    is not a proposal), `AiProposalSegment(AiProposal Proposal)`, `AiInvalidProposalSegment(string Raw, string Error)`.
  - `AiProposal` abstract record: `RequestProposal(HttpRequestDefinition Request, IReadOnlyList<string> Notes)`,
    `ScriptProposal(ScriptLanguage Language, ScriptPhase Phase, string Code, IReadOnlyList<string> Warnings)`,
    `DocumentationProposal(string Markdown)`.
  - Request JSON (` ```yaapic-request `), source-generated `AiRequestDto`: `{ "name", "method", "url", "query": [{"name","value"}],
    "headers": [{"name","value"}], "body": {"kind": "none|json|text|xml|form|urlencoded", "text", "fields": [{"name","value"}]},
    "auth": {"kind": "none|basic|bearer|apikey", "username", "password", "token", "key", "value", "location": "header|query"},
    "preRequestScript", "postResponseScript" }`; unknown properties ignored; `method` one of the known methods (else error); `url` not
    empty; scripts in the requested language. Mapped to an HTTP `HttpRequestDefinition` with a new `Guid`, default settings.
  - `AiProposalParser.Parse(string answer, ScriptLanguage scriptLanguage, ScriptPhase defaultPhase)`: line-based fence scan (```` ``` ````
    and `~~~`, info string first word, case-insensitive); an unterminated fence at the end becomes text (stopped answers); `javascript`,
    `js` -> script when `scriptLanguage` is JavaScript; `lua` -> script when Lua; a script in the other language becomes a code segment
    with note "This script is in {0}; the request uses {1}."; scripts containing `pm.` pass through `ScriptConverter` (warnings kept);
    `markdown`/`md` -> documentation; at most the **first** proposal block of each kind is a proposal, later ones are code segments.
  - Errors are localised strings ("This proposal could not be read: {0}").

## Out of scope

Diffs and applying (M9-77).

## Acceptance criteria

- [x] Tests: text only; one request block (every field mapped); invalid JSON, unknown method and empty URL give invalid segments;
  JavaScript and Lua scripts; a `pm.test` script converted with its warnings; wrong-language script; markdown; two request blocks (second
  is code); unterminated fence; `~~~` fences; CRLF answers.
- [x] Strings EN and FR; architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(core): parse AI answers into proposals`
