# M9-89: AI assistant docs

Status: todo
Platform: any
Depends on: M9-81, M9-84, M9-87, M9-88

## Goal

The documentation matches what the AI assistant track delivered, with the privacy model stated where users will read it.

## Design decisions

- Read first: ADRs 0035 and 0036, M7-71 (same kind of card), the Notes sections of the M9-60 to M9-88 cards.
- New `docs/ai-assistant.md` (user level): off by default and per workspace; turning it on (providers, presets, local servers, keys in the
  vault); **what is sent and what never is** (the ADR 0036 lists, redaction rules and their limits, the preview); features and where they
  are; reviewing and applying proposals (nothing is sent or run automatically); tokens and cost; errors and rate limits;
  troubleshooting (401 key refused, 404 model not found, `http` refused for a remote host, vault locked, local server not running).
- `docs/architecture.md`: an "AI assistant (milestone 9)" section with a small diagram in the existing style: view models ->
  `AiAssistantService` -> (`AiTaskContext`/`AiContextBuilder`/`AiRedactor`, `AiPromptBuilder`/`AiOutboundPreview`,
  `AiProposalParser`/`AiProposalDiff`) -> `IAiProvider` -> `AnthropicMessagesProvider` / `OpenAiCompatibleProvider` (over `SseReader`);
  `IAiSettingsStore` -> `.yaapic/ai.json`; `AiKeyStore` -> vault.
- `docs/file-format.md`: the `.yaapic/ai.json` shape (per user, git-ignored) and the vault `AiProvider` entry kind.
- `docs/dependencies.md`: no new package (state it).
- `README.md` (repository root): the feature list gains "optional AI assistant (off by default, bring your own provider or local model)".
- The user wiki pages, if the wiki track (ADR 0030) has a page list, get an "AI assistant" page entry (follow ADR 0030's process).

## Out of scope

Screenshots (M9-88), the milestone summary block in `docs/tasks/README.md` (written by the milestone 9 docs card that covers all tracks).

## Acceptance criteria

- [ ] The documents above are updated and their relative links work (open each).
- [ ] No code changed; the build still has 0 warnings.

## Suggested commit message

`docs: document the AI assistant`

## Notes

- Wiki page written for the Windows views (branch `docs/wiki-plugins-and-ai`): `docs/wiki/AI-Assistant.md`, with three images reused from
  `docs/screenshots/m9-ai/` (light theme: settings, consent, preview; they come from the loopback stub, not from the wiki sample workspace,
  and are not registered in `tools/wiki/Capture-Wiki.ps1`), and cross-links in Secrets and the vault, Scripting, Keyboard shortcuts and
  Troubleshooting. The card status stays `todo`: it also depends on the Avalonia cards.
- Still to do for the Avalonia docs: describe and check the macOS and Linux panel, settings, consent, preview and review dialogs, retake the
  screenshots with the wiki capture tooling, and confirm Ctrl+Enter, the masked `Authorization` header with a real remote provider and
  the Ollama and LM Studio servers. `docs/ai-assistant.md` and the other documents of this card are not written by this note.
- The panel command "Document this request" exists in the view model but no control reaches it in the Windows view, so the wiki does
  not describe it.
