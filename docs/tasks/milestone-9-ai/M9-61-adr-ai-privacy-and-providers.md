# M9-61: ADR 0036: AI privacy, providers and API keys

Status: done
Platform: any
Depends on: M9-60

## Goal

Write ADR 0036: when anything may leave the machine, what is sent and how it is minimised, redacted and previewed, the two provider wire
formats, transport rules, rate limits, API key storage, tokens and cost, and how it is tested without network. Docs only. The decisions
below are final.

## Design decisions (to record in the ADR)

- **Opt-in**: per user and per workspace in `.yaapic/ai.json` (git-ignored); off by default; usable only when enabled, consented
  (consent version 1) and configured, else `AiNotReadyException` and no provider call; no background traffic, no telemetry.
- **Options considered**: global preference / committed workspace file / `.yaapic/ai.json` (chosen); environment variables / settings
  file / vault (chosen) for keys; resolved request / templated definition (chosen) as context.
- **Context parts**: `Request` (saved definition with `{{templates}}`), `Response` (status, headers, body excerpt 8 KiB default),
  `Failure`, `Tests`, `Script`, `Folder`, `Variables` (names only), `UserText`. Never: variable or vault values, history, cookies,
  certificates, files.
- **Redaction order**: sensitive headers, sensitive query/form names, auth fields (unless a pure `{{name}}`), `ISecretRedactor`, token
  shapes (JWT, `Bearer`, PEM private keys); counted per part.
- **Preview**: `AiOutboundPreview` (host, model, exact system prompt and messages, characters, ~tokens = characters / 4, redactions);
  shown before every send while `previewEachMessage` (default on), else before the first message of a conversation; parts can be
  unticked; what is sent is the previewed object.
- **Providers**: `IAiProvider` port and event model; Anthropic Messages API (`anthropic-version: 2026-10-21`, SSE events, status
  mapping including 529) and OpenAI-compatible Chat Completions (OpenAI, Ollama, LM Studio presets, `stream_options.include_usage`,
  `[DONE]`); both use `SseReader`; no hard-coded model id ("Load models").
- **Transport**: dedicated `HttpClient`, `https` required except on loopback, no redirects, 60 s headers / 60 s idle / 10 min total.
- **Keys**: vault, `SecretOwnerKind.AiProvider`, one per provider kind; vault locked blocks sending; keyless local providers allowed.
- **Tokens and cost**: last answer and conversation totals; cost only with user-entered prices; nothing persisted.
- **Testing**: `FakeAiProvider` and fake `HttpMessageHandler`; zero-request assertion with the assistant off.

## Out of scope

Code, UI.

## Acceptance criteria

- [x] `docs/adr/0036-ai-privacy-and-providers.md` contains every decision above (status Accepted, options considered, Native AOT notes,
  accepted limits).
- [x] `docs/adr/README.md` lists ADR 0036 (added by the milestone 9 index merge step).
- [x] No code changed; the build still has 0 warnings.

## Suggested commit message

`docs(adr): add ADR 0036 AI privacy, providers and API keys`
