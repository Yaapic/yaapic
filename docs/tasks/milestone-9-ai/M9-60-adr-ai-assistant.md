# M9-60: ADR 0035: optional AI assistant

Status: done
Platform: any
Depends on: none

## Goal

Write ADR 0035, the reference for the optional AI assistant of milestone 9: layers, features, proposals and their review, the
conversation, the assistant panel and error display. Privacy, providers and keys are ADR 0036 (M9-61). Docs only. The decisions below
are final.

## Design decisions (to record in the ADR)

- **Layers.** Core `src/Yaapic.Core/Ai/` decides everything (provider port, settings model, context, redaction, prompts, preview,
  parsing, diffs, `AiAssistantService`); Infrastructure `src/Yaapic.Infrastructure/Ai/` has the two provider adapters and the settings
  file store; ViewModels `src/Yaapic.ViewModels/Ai/`; the App projects only render. No assistant in `yaapic-cli`.
- **Options considered**: (1) no assistant (rejected); (2) vendor SDKs (rejected: two dependencies to prove under AOT for one endpoint
  each); (3) a tool-calling agent that sends requests or runs scripts (rejected: acts without review); (4) a chat panel plus task actions
  whose results are always reviewed (chosen).
- **Features**: generate a request (description, pasted documentation; a pasted cURL command is converted locally by `CurlImporter`
  with no AI call), explain a response or a send failure, generate tests (post-response tests and assertions, JavaScript or Lua as the
  request; `pm.*` answers converted by `ScriptConverter`), write documentation (folder description; request Markdown copy-only), chat.
- **Proposals.** Fenced blocks ` ```yaapic-request ` (JSON), ` ```javascript ` / ` ```lua `, ` ```markdown ` parsed into
  `RequestProposal`, `ScriptProposal`, `DocumentationProposal`. Every proposal goes through a review dialog with a diff; applying changes
  only the editor draft (dirty, unsaved), never sends a request, never runs a script.
- **Conversation**: in memory only, one per window, one call in flight, Stop cancels, last 20 messages sent, proposals parsed when the
  answer completes.
- **Panel**: docked right of the request tabs, not a `ShellSection`, shown only with the `Requests` section, toggled by a toolbar
  button, the palette and Ctrl+Shift+I (Cmd+Shift+I), width in `PaneWidths.Assistant` (380, 300 to 640), not detachable; when off for
  the workspace it explains that nothing is sent and offers "Set up..."; editor actions hidden while off.
- **Errors**: shown as system lines with a manual "Retry" (after `Retry-After`), no automatic retry; refusal and output-limit messages.
- **Out of scope**: tools/agents, executing anything, workspace indexing, saved conversations, images, CLI, protocol-specific proposals,
  a request description field, shipped prices, several provider profiles.

## Out of scope

Code, UI.

## Acceptance criteria

- [x] `docs/adr/0035-ai-assistant.md` contains every decision above (status Accepted, the four options considered, Native AOT notes).
- [x] `docs/adr/README.md` lists ADR 0035 (added by the milestone 9 index merge step).
- [x] No code changed; the build still has 0 warnings.

## Suggested commit message

`docs(adr): add ADR 0035 optional AI assistant`
