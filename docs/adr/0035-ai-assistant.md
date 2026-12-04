# ADR 0035: Optional AI assistant

Status: Accepted

See also: [ADR 0036](0036-ai-privacy-and-providers.md) (what is sent, providers, API keys; read it with this one),
[ADR 0009](0009-scripting.md) (the `yaapic.*` script API the generated tests use), [ADR 0010](0010-secret-vault.md) (vault and
redaction), [ADR 0015](0015-response-diff-and-code-generation.md) (the line diff reused for reviews), [ADR 0017](0017-import-export-formats.md)
(the cURL importer reused for pasted commands), [ADR 0023](0023-automation-views-in-main-window.md) and
[ADR 0029](0029-detachable-automation-views.md) (main window layout). Cards M9-60 to M9-89 implement this ADR and ADR 0036.

## Context

Milestone 9 adds an AI assistant that helps write and understand requests. Yaapic is a local-first tool whose workspaces hold
credentials and private API data, so the assistant must be **optional, off by default, and never send anything** until the user turns
it on for a workspace and agrees to what is sent. It must also never act on its own: a model's answer is a proposal the user reviews.
This ADR fixes the behaviour (features, user interface, proposals, conversation, errors); ADR 0036 fixes privacy, providers and keys.

## Options considered

1. **No assistant; users paste into a chat site themselves.** Rejected: the product plan lists an optional assistant, and pasting by
   hand sends whole requests with their secrets, which the assistant can redact.
2. **A provider SDK per vendor (official Anthropic and OpenAI .NET packages).** Rejected: two dependencies whose Native AOT behaviour
   must be proven, one of them still needed for OpenAI-compatible local servers, for one endpoint each. Plain `HttpClient` plus
   source-generated `System.Text.Json` covers both wire formats in a few hundred lines (ADR 0036).
3. **An agent that calls tools (send requests, edit files, run scripts) by itself.** Rejected: it would act without review and send
   real requests with real credentials. The assistant only produces text and proposals.
4. **A chat panel plus a fixed set of task actions, every result applied through a review (chosen).**

## Native AOT risks

None new. `HttpClient`, `SseReader` (Core, milestone 7), `System.Text.Json` source generators, no reflection, no package.

## Decision

### Layers

- **Core** (`src/Yaapic.Core/Ai/`) owns everything that decides: the provider port `IAiProvider`, the settings model and store port,
  context building and redaction, prompt building, the outbound preview, response parsing into proposals, proposal diffs, and the
  `AiAssistantService` that gates, sends, streams, cancels and counts tokens.
- **Infrastructure** (`src/Yaapic.Infrastructure/Ai/`) holds the two provider adapters (`AnthropicMessagesProvider`,
  `OpenAiCompatibleProvider`) and the settings file store.
- **ViewModels** (`src/Yaapic.ViewModels/Ai/`) expose the settings, the assistant panel, the outbound preview and the proposal
  review. The two App projects only render them (WinUI on Windows, Avalonia on macOS and Linux).
- `yaapic-cli` has no assistant.

### Features (first set)

| Feature | Starts from | Context attached by default | Result |
|---|---|---|---|
| Generate a request | "New request from description..." (tab strip "+" menu, palette) or the panel | a description, a pasted cURL command or pasted documentation typed by the user; the names of the variables of the active scopes | a request proposal opened as a new unsaved tab |
| Explain a response or an error | "Explain" in the response panel (also for a send failure) | the request, the response (status, headers, body excerpt) or the failure message, the test results of the last send | text in the panel |
| Generate tests | "Generate tests" in the Scripts tab | the request, the response of the last send when there is one, the current post-response script | a post-response script proposal (tests and assertions with `yaapic.test`/`yaapic.expect`) in the request's script language (JavaScript or Lua) |
| Write documentation | "Write description" in the folder settings; "Document this request" in the panel | the folder and its requests (names, methods, URLs), or the request | a folder description proposal, or Markdown text for a request (copy only: requests have no description field) |
| Chat | the panel input | the active request when "Include the active request" is on (default on) | text, and any fenced proposal block the answer contains |

- **Pasted cURL short-cut.** "New request from description..." first tries `CurlImporter` on the text. If it parses as a single cURL
  command, the request is built locally and opened as a new tab with **no AI call** (and the dialog says so). Only other text goes to
  the provider.
- **Assertions** are not a separate feature: "Generate tests" asks for tests built from assertions on status, headers, timing and the
  JSON body shape of the response.
- **Scripts in Postman style.** When an answer uses `pm.*`, the script is converted with `ScriptConverter` (Postman to `yaapic.*`) before
  it is proposed; the review shows the converted script and the conversion warnings.

### Proposals and review

- The model is asked to put machine-readable results in fenced blocks with fixed info strings: ` ```yaapic-request ` (one JSON object,
  schema in M9-69), ` ```javascript ` / ` ```lua ` (a script), ` ```markdown ` (documentation). Everything else is shown as text.
- `AiProposalParser` turns blocks into `AiProposal` values: `RequestProposal` (an `HttpRequestDefinition` with a new id, HTTP only),
  `ScriptProposal` (language, code, phase `PostResponse` unless the user asked for a pre-request script), `DocumentationProposal`
  (Markdown). An invalid block is shown as text with "This proposal could not be read: {0}" and is never applied.
- **Every proposal goes through a review.** A proposal card in the conversation has a "Review..." button that opens the review dialog:
  - request: a field list (method, URL, params, headers, body, auth kind, scripts) with the proposed values; "Open as new tab" opens
    it with `TabsViewModel.OpenAsNew` (unsaved); "Apply to the active request" shows a field-by-field diff (line diff of
    `LineDiff` for body and scripts) and replaces the fields of the editor draft;
  - script: a line diff against the current script with "Replace" or "Append" (append adds a blank line and the code);
  - documentation: a line diff against the folder description with "Apply", or "Copy" for request Markdown.
- Applying only changes the **editor draft** (the tab becomes dirty; nothing is saved). It **never sends a request and never runs a
  script**. Undo is the editor's normal discard/undo.
- Variable syntax is kept: proposals use `{{name}}`; a proposed name that does not exist in the active scopes is listed in the review
  as "Unknown variable: {0}" (information only).

### Conversation

- One conversation per workspace window, in memory only: never saved, never in the history, dropped when the workspace closes.
  "New conversation" clears it.
- At most one model call in flight. "Stop" cancels it (the HTTP stream is aborted); the partial answer stays, marked "Stopped".
- Turns sent to the provider: the last 20 messages; older ones are dropped from what is sent with a system line "Older messages are no
  longer sent."
- The answer streams into the panel as it arrives. Proposal blocks are parsed when the answer is complete (or stopped: a stopped
  answer's unterminated block is not a proposal).
- Context is attached per user message (the preview of ADR 0036 shows it); the text the user types is never rewritten.

### Assistant panel (main window)

- A panel docked on the **right** of the main area, next to the request tabs; not a `ShellSection` (it works on the active request).
  It shows only while the section is `Requests`; switching section hides it and keeps its state. Not detachable.
- Toggled by an "Assistant" button in the title bar area next to the existing toolbar buttons, the palette entry "Toggle assistant"
  and **Ctrl+Shift+I** (Cmd+Shift+I on macOS). Its open state is not saved (it starts closed). Its width is remembered in
  `PaneWidths.Assistant` (default 380, min 300, max 640 dip).
- Content, top to bottom: header (title "Assistant", provider and model in muted text, "New conversation", "Settings", close);
  messages (user, assistant, system lines; assistant text rendered as plain text with code blocks in the read-only code editor style;
  proposal cards); context chips ("Active request: {name}", "Response", removable for the next message); input box (multi-line,
  Ctrl+Enter sends) with "Send" / "Stop"; status line (tokens and cost, ADR 0036).
- **When the assistant is off for the workspace** the panel shows "The AI assistant is off for this workspace. Nothing is sent
  anywhere until you turn it on." and a "Set up..." button (opens the settings). The editor actions ("Explain", "Generate tests",
  "Write description", "New request from description...") are **hidden** while the assistant is off.
- Keyboard and accessibility: every button has a tooltip and an accessible name; the message list is a list with each message's text as
  its accessible name; focus goes to the input when the panel opens.

### Errors

- Provider errors (ADR 0036 kinds) show as a system line in the conversation with the message and, when retryable, a "Retry" button
  (enabled after the `Retry-After` delay, counted down). **No automatic retry.**
- A refused answer (model refusal) shows "The provider declined to answer this request."
- An answer cut by the output limit shows "The answer reached the output limit ({0} tokens)."

### Localisation

Every string (EN and FR) goes in `strings.en.json` / `strings.fr.json`. Prompts sent to the model are in English whatever the UI
language; the system prompt asks the model to answer in the UI language for explanations (scripts and identifiers stay English).

### Out of scope

Tool use or agents, sending requests or running scripts from the assistant, embeddings or indexing a whole workspace, saving
conversations, several conversations at once, images, voice, an assistant in `yaapic-cli`, assistant for protocol requests (WebSocket,
gRPC...: their requests are sent as context but no proposal applies to their options), a request description field, mock or flow
generation, a shipped price table, more than one provider profile per workspace.
