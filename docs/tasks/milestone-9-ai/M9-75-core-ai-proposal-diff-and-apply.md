# M9-75: Core: proposal diffs and application

Status: todo
Platform: any
Depends on: M9-69

## Goal

Pure functions that show what a proposal changes and produce the new definition or text, so applying never does more than the review
showed (ADR 0035, "Proposals and review").

## Design decisions

- Read first: ADR 0035; `src/Yaapic.Core/Diff/LineDiff.cs` and `DiffLine`; M9-67 (the stable request rendering, reused per field).
- `src/Yaapic.Core/Ai/AiProposalDiff.cs`:
  - `AiFieldChange(string Field, string Before, string After, IReadOnlyList<DiffLine> Lines)` (field names localised: Method, URL,
    Query parameters, Headers, Body, Authentication, Pre-request script, Post-response script); unchanged fields are omitted.
  - `IReadOnlyList<AiFieldChange> ForRequest(HttpRequestDefinition current, RequestProposal p)`: compares the rendered text of each
    field; `Lines` from `LineDiff.Compute` (empty list when either side is over `LineDiff.MaxTotalLines`: the view shows before/after
    only).
  - `HttpRequestDefinition ApplyRequest(HttpRequestDefinition current, RequestProposal p)`: keeps `Id`, `Name` (unless current name is
    empty), `Protocol` (only HTTP requests accept "Apply to the active request": `bool CanApplyTo(current)`), settings and options;
    replaces method, URL, params, headers, body, auth (kind and fields of that kind; other auth settings kept) and the script blocks the
    proposal sets.
  - `IReadOnlyList<DiffLine> ForText(string before, string after)`.
  - `string AppendScript(string current, string code)`: current trimmed end + blank line + code (just code when current is blank).
  - `IReadOnlyList<string> UnknownVariables(string text, IEnumerable<string> known)`: `{{name}}` references (not `{{$dynamic}}`)
    missing from `known`.

## Out of scope

Calling the editor (M9-79).

## Acceptance criteria

- [ ] Tests: only changed fields listed; apply keeps id, settings, protocol and untouched scripts; `CanApplyTo` false for a WebSocket
  request; append with blank and non-blank scripts; unknown variables ignore dynamic ones; oversize diff gives an empty line list.
- [ ] Strings EN and FR; architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(core): diff and apply AI proposals`
