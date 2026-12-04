# M9-68: Core: AI prompts and outbound preview

Status: todo
Platform: any
Depends on: M9-67

## Goal

The system prompt and task prompts of every feature, and `AiOutboundPreview`, the exact object shown to the user and then sent
(ADR 0035, "Features"; ADR 0036, "Preview of what will be sent").

## Design decisions

- Read first: ADR 0035, ADR 0036; ADR 0009 (the `yaapic.*` API names: `yaapic.test`, `yaapic.expect`, `yaapic.response`,
  `yaapic.environment`), `src/Yaapic.UI.Abstractions/Editing/ScriptSnippetCatalogue.cs` (examples of valid snippets to quote).
- `src/Yaapic.Core/Ai/`:
  - `AiTask` enum: `Chat`, `GenerateRequest`, `ExplainResponse`, `GenerateTests`, `WriteDocumentation`.
  - `AiPromptBuilder` static: `string System(AiTask task, ScriptLanguage scriptLanguage, string uiLanguageName)` built from constant
    English text: the role ("You help users of Yaapic, an API client."), the output contract (fenced blocks ` ```yaapic-request ` with the
    JSON schema of M9-69, ` ```javascript ` or ` ```lua ` for scripts using only the `yaapic.*` API with a short API summary,
    ` ```markdown ` for documentation; at most one proposal block per answer), the rules (keep `{{variable}}` references, never invent
    secrets, put placeholders `{{name}}` for credentials, explanations in `{uiLanguageName}`), and the task paragraph.
    `string TaskText(AiTask task, string? userText)`: the user message text for quick actions ("Explain this response.",
    "Write tests for this request...", etc.); chat uses the user text unchanged.
  - `AiOutboundPreview` record: `AiProviderKind Provider`, `string Host`, `string Model`, `string System`,
    `IReadOnlyList<AiMessage> History` (earlier turns, as they will be sent), `string UserText`, `IReadOnlyList<AiContextPart> Parts`,
    `IReadOnlySet<int> Excluded` (indexes of unticked parts); computed `string ComposeUserMessage()` (included parts as
    `### {Title}\n{Text}\n\n` then the user text), `int Characters` (system + history + composed message), `int EstimatedTokens`
    (`(Characters + 3) / 4`), `int Redactions` (included parts); `WithExcluded(int index, bool excluded)`; `AiChatRequest ToRequest(int
    maxOutputTokens)`.
- Prompts are constants in code (no resource files), covered by a snapshot test so a change is visible in review.

## Out of scope

Parsing answers (M9-69), sending (M9-72).

## Acceptance criteria

- [ ] Tests: snapshot of each task's system prompt for JavaScript and Lua; the composed message includes only ticked parts in order;
  characters, estimate and redactions follow exclusions; `ToRequest` carries history then the composed message.
- [ ] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(core): add AI prompts and the outbound preview`
