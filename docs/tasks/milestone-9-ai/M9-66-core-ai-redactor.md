# M9-66: Core: AI context redaction

Status: done
Platform: any
Depends on: M9-62

## Goal

`AiRedactor`, which removes credentials from everything the assistant may send, and counts what it removed (ADR 0036, "Redaction").

## Design decisions

- Read first: ADR 0036, ADR 0010 ("Leak control"); `src/Yaapic.Core/Secrets/ISecretRedactor.cs`, `SecretRedactor.cs`, `SecretMask.cs`;
  `src/Yaapic.Domain/Http/RequestAuth.cs` and the OAuth 2.0, JWT and AWS v4 settings records.
- `src/Yaapic.Core/Ai/AiRedactor.cs`, constructor `(ISecretRedactor secrets)`. Mask: `const string Mask = "<redacted>"`.
  - `static bool IsSensitiveName(string name)`: exact (case-insensitive) `Authorization`, `Proxy-Authorization`, `Cookie`, `Set-Cookie`,
    or contains `token`, `secret`, `password`, `passwd`, `api-key`, `apikey`, `api_key`, `session`, `signature`.
  - `KeyValueEntry RedactPair(KeyValueEntry e, ref int count)`: value masked when the name is sensitive and the value is not a pure
    template; then `RedactText` on the value.
  - `RequestAuth RedactAuth(RequestAuth auth, ref int count)`: `Password`, `Token`, API key `Value`, OAuth client secret, password and
    refresh token, JWT secret and private key, AWS secret key and session token masked unless the field is exactly one `{{name}}`
    (trimmed); usernames, key names, URLs and other non-secret fields kept.
  - `string RedactText(string text, ref int count)`: `ISecretRedactor.Redact` (counts each `SecretMask.Value` it introduced), then regexes
    (source-generated `[GeneratedRegex]`, no reflection): JWT `eyJ[A-Za-z0-9_-]+\.[A-Za-z0-9_-]+\.[A-Za-z0-9_-]*`, `Bearer\s+[A-Za-z0-9._~+/=-]{8,}`
    (keeps the word `Bearer`), PEM blocks `-----BEGIN [A-Z ]*PRIVATE KEY-----` ... `-----END [A-Z ]*PRIVATE KEY-----`. Template references
    `{{...}}` are never touched (a match inside a template is skipped).
  - `bool IsPureTemplate(string value)`: `^\s*\{\{[^{}]+\}\}\s*$`.

## Out of scope

Choosing what is sent (M9-67).

## Acceptance criteria

- [x] Tests in `Yaapic.Core.Tests/Ai/`: every sensitive header name and a non-sensitive one; `{{token}}` kept; each auth kind's secret
  fields masked and template fields kept; a vault value masked through a fake `ISecretRedactor`; JWT, `Bearer abc...` and a PEM private
  key masked in a JSON body; a JWT-looking text inside `{{...}}` kept; counts exact for a mixed sample.
- [x] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(core): add the AI context redactor`
