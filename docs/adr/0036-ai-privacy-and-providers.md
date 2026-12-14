# ADR 0036: AI assistant privacy, providers and API keys

Status: Accepted

See also: [ADR 0035](0035-ai-assistant.md) (assistant behaviour), [ADR 0010](0010-secret-vault.md) (vault, redactor),
[ADR 0026](0026-realtime-protocols.md) (the `SseReader` reused for streaming), [ADR 0008](0008-collections-globals-history-storage.md)
(`.yaapic/` is per user and git-ignored).

## Context

The assistant of ADR 0035 sends text to a third-party model or to a local model server. Workspaces hold tokens, passwords, cookies and
private response data. This ADR fixes when anything may leave the machine, what is sent, how it is minimised and shown first, which
providers are supported and how, and where API keys live.

## Options considered

- **Where the opt-in lives.** (1) A global preference: rejected, enabling it for one client's workspace would enable it for all.
  (2) The workspace files (committed): rejected, a teammate's clone would be opted in without consenting and the provider URL is
  per-user. (3) **Per user and per workspace in `.yaapic/ai.json` (chosen).**
- **Where API keys live.** (1) Environment variables: rejected (hidden state, no UI). (2) The settings file: rejected (plain text).
  (3) **The workspace vault, under a new owner kind (chosen)**: encrypted, already unlocked with the workspace, and its values are
  automatically part of the redactor's list, so a key can never be echoed into a context.
- **What is sent.** (1) The resolved request as sent: rejected, it holds resolved secrets. (2) **The saved definition with `{{templates}}`,
  redacted (chosen).**

## Native AOT risks

None. `HttpClient` (a dedicated instance, not the request transport), `SseReader`, `System.Text.Json` source-generated contexts for the
wire DTOs, no reflection, no new package.

## Decision

### Off by default, per-workspace opt-in

- `AiSettings` (Core) in `.yaapic/ai.json` (per user, git-ignored, source-generated JSON, written atomically, `version: 1`):
  `enabled` (false), `consentVersion` (int, 0 = never consented), `consentedAt`, `provider` (`anthropic` | `openai-compatible`),
  `baseUrl`, `model`, `maxOutputTokens` (4096, 256 to 64000), `responseExcerptBytes` (8192, 0 to 65536), `previewEachMessage` (true),
  `inputPricePerMillion` and `outputPricePerMillion` (nullable decimals, user-entered, in the user's currency; no shipped price table).
  A missing or unreadable file means the defaults (off). An unknown `version` is read as off and not overwritten until the user saves.
- **The assistant is usable only when** `enabled` is true **and** `consentVersion` equals the current consent version (1) **and** the
  provider is configured (base URL, model, and a key when the provider needs one). Otherwise `AiAssistantService` refuses every call
  with `AiNotReadyException` and no provider is ever called.
- **Turning it on** shows a consent dialog once per workspace (and again if the consent version changes): which provider host receives
  data, what is sent (the list below), that the provider's own retention policy applies, that local servers keep data on the machine.
  "Turn on" stores `enabled` and the consent; "Cancel" changes nothing. Turning it off keeps the provider settings and the key.
- **No background traffic.** Nothing calls the provider except an explicit user action: sending a message, a quick action, "Load models"
  or "Test connection" in the settings. No telemetry, no usage reporting, no update of model lists at start-up.

### What is sent (data minimisation)

`AiContextBuilder` builds the context as a list of `AiContextPart(kind, title, text, redactions)`. Kinds and content:

- `Request`: name, protocol, method, URL, params, headers, body, auth **kind** and auth fields, scripts, settings, as **saved with
  `{{templates}}`**, never resolved values. Rendered as a stable text (M9-67), not YAML.
- `Response`: status, reason, timing total, headers, and the first `responseExcerptBytes` of the body (UTF-8, cut at a character
  boundary, "[truncated, {n} bytes total]"); binary bodies are "[binary body, {n} bytes]".
- `Failure`: the send failure kind and message.
- `Tests`: test names, pass/fail and messages of the last send (already redacted by ADR 0010).
- `Script`: the current script of the phase concerned.
- `Folder`: folder name, description, child request names, methods and URLs.
- `Variables`: the **names** of the variables of the active scopes, never their values.
- `UserText`: what the user typed or pasted (sent as typed, after the secret redactor only).

Never sent: variable values, vault values, the history, cookies jar, client certificates and their passwords, other requests' bodies,
files from disk (form-data file parts are "[file: {name}]"), environment names other than the active one.

### Redaction

`AiRedactor` runs on every part before the preview, in this order:

1. **Sensitive headers**: the values of `Authorization`, `Proxy-Authorization`, `Cookie`, `Set-Cookie`, and any header whose name
   contains (case-insensitive) `token`, `secret`, `password`, `api-key`, `apikey`, `session` or `signature` become `<redacted>`.
2. **Sensitive query parameters and form fields**: the same name rule.
3. **Auth fields**: password, token, client secret, API key value, JWT secret or private key, AWS secret key and session token, Digest
   password, OAuth refresh token become `<redacted>`, **unless** the field is exactly one `{{name}}` template (a variable name is not a
   secret and helps the model).
4. **Vault values**: the existing `ISecretRedactor` (every unlocked secret value, longest first, including AI API keys) on the whole text.
5. **Common token shapes** in bodies and texts: JWTs (`eyJ` + two dots), `Bearer <token>`, and PEM private key blocks become
   `<redacted>`.

Each replacement counts in `redactions`. Template references `{{name}}` are never redacted. Redaction is best effort (encoded secrets are
not detected, ADR 0010 limits); the preview is the user's final check.

### Preview of what will be sent

- `AiOutboundPreview` holds: provider host, model, the exact system prompt, the exact messages (with the context parts), the character
  count, an estimated token count (characters / 4, shown with "~"), and the redaction count.
- When `previewEachMessage` is on (default), every send first shows the preview dialog: each context part with a checkbox (unticking
  removes it from this message), the full text read-only, "Send" and "Cancel". With it off, the first message of each conversation is
  still previewed; later ones are sent directly.
- What is sent is exactly what the preview showed (the service sends the previewed object; it is not rebuilt).

### Providers

`IAiProvider` (Core): `AiProviderKind Kind`, `IAsyncEnumerable<AiStreamEvent> StreamAsync(AiChatRequest request, CancellationToken ct)`,
`Task<IReadOnlyList<string>> ListModelsAsync(CancellationToken ct)`. `AiChatRequest(model, system, messages (role `User` |
`Assistant`, text), maxOutputTokens)`. Events: `AiTextDelta(text)`, `AiUsage(inputTokens?, outputTokens?)`,
`AiCompleted(AiStopReason: EndTurn | MaxTokens | Refused | Other)`. Failures throw `AiProviderException(AiErrorKind kind, string message,
int? httpStatus, TimeSpan? retryAfter)` with kinds `Unauthorized`, `Forbidden`, `ModelNotFound`, `RateLimited`, `Overloaded`,
`RequestTooLarge`, `BadRequest`, `ServerError`, `Network`, `Timeout`, `InvalidResponse`. Retryable: `RateLimited`, `Overloaded`,
`ServerError`, `Network`, `Timeout`.

1. **Anthropic Messages API** (`anthropic`), default base URL `https://api.anthropic.com`: `POST {base}/v1/messages` with headers
   `x-api-key`, `anthropic-version: 2026-10-21`, `content-type: application/json`; body `model`, `max_tokens`, `system`, `messages`,
   `stream: true` (no sampling parameters: recent models reject them). Stream events read with `SseReader`: `message_start`
   (`message.usage.input_tokens`), `content_block_delta` with `delta.type` `text_delta` (other delta types such as thinking are ignored),
   `message_delta` (`usage.output_tokens`, `delta.stop_reason`: `end_turn`/`stop_sequence` -> `EndTurn`, `max_tokens` -> `MaxTokens`,
   `refusal` -> `Refused`), `message_stop`, `ping` (ignored), `error` (mapped by `error.type`). HTTP errors map by status: 400
   `BadRequest`, 401 `Unauthorized`, 403 `Forbidden`, 404 `ModelNotFound`, 413 `RequestTooLarge`, 429 `RateLimited` (with
   `retry-after`), 500 `ServerError`, 529 `Overloaded`; the message is `error.message` of the JSON body. Models: `GET {base}/v1/models`
   (`data[].id`, paged with `has_more`/`last_id`/`after_id`, at most 5 pages).
2. **OpenAI-compatible Chat Completions** (`openai-compatible`), presets: OpenAI `https://api.openai.com/v1`, Ollama
   `http://localhost:11434/v1`, LM Studio `http://localhost:1234/v1`, or any URL. `POST {base}/chat/completions` with
   `Authorization: Bearer {key}` (omitted when no key); body `model`, `messages` (system first, role `system`), `max_tokens`, `stream:
   true`, `stream_options: {include_usage: true}`. SSE `data:` lines are JSON chunks (`choices[0].delta.content`,
   `choices[0].finish_reason`: `stop` -> `EndTurn`, `length` -> `MaxTokens`, `content_filter` -> `Refused`; `usage.prompt_tokens` /
   `completion_tokens` in the last chunk); `data: [DONE]` ends the stream. Errors by status as above (429 `RateLimited`, 503
   `Overloaded`), message from `error.message`. Models: `GET {base}/models` (`data[].id`). Missing usage means "Tokens: unknown".
- **No model id is hard-coded.** The model is a text field filled by "Load models" (the provider's list) or typed.
- **Transport rules.** A dedicated `HttpClient` per provider (no cookies, no client certificates, no proxy settings of the request
  transport; system proxy as `HttpClient` does by default). The base URL must be `https`, except for a loopback host (`localhost`,
  `127.0.0.1`, `[::1]`), where `http` is allowed; any other `http` URL is refused in the settings with "Use https for a remote
  provider." Redirects are not followed. Time limits: 60 s to the response headers, 60 s without any stream data, 10 min in total;
  each maps to `Timeout`.
- **Rate limits.** No automatic retry (ADR 0035). `RateLimited` and `Overloaded` carry `retryAfter` from the `retry-after` header
  (seconds, capped at 10 min; absent: 30 s suggested).

### API keys

- Stored in the workspace vault with a new `SecretOwnerKind.AiProvider`, `SecretRef(AiProvider, Guid.Empty, "<provider id>")` (one key
  per provider kind, so switching provider keeps each key). Never in `ai.json`, never in workspace files, never logged.
- Needs the vault: when it is not created, the settings offer the existing vault setup; when locked, the assistant shows "Unlock the
  vault to use the AI assistant." and sends nothing. OpenAI-compatible providers on a loopback host may have no key.
- The key field in the settings is masked, with "Show" and "Remove key". Being a vault value, the key is in the redactor's list.

### Tokens and cost

The panel status line shows the tokens of the last answer and the conversation total ("Tokens: {in} in, {out} out"), and, when both
prices are set, "Cost: ~{amount}" computed as tokens / 1 000 000 x price (rounded to 4 decimals, no currency symbol). The estimate
before sending is in the preview. Nothing is persisted.

### Testing

Every test uses `FakeAiProvider` (scripted events and failures) or the adapters over a fake `HttpMessageHandler` with canned SSE bodies.
No test touches the network. A composition test asserts that with the assistant off, a counting handler sees zero requests after every
UI action of the panel.

## Accepted limits

- Redaction is best effort; a secret typed literally in a body that is not a vault value and not a known token shape is sent.
- The provider's retention and training policies are outside Yaapic's control; the consent dialog says so.
- Token estimates before sending are approximate (characters / 4).
- One provider profile per workspace; each workspace is set up separately.
- An older Yaapic reading a vault that holds an `AiProvider` entry skips that entry with a load warning (unknown owner kind, the
  file is not refused); if that older version then saves the vault, the AI keys are dropped and must be entered again.
