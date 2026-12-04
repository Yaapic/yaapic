# M9-47: Core: plugin authentication method

Status: todo
Platform: any
Depends on: M9-40, M9-43, M9-46

## Goal

A request with plugin authentication is signed by the plugin when it is sent, everywhere a request is sent: the editor, the Runner,
monitors, load tests, protocol handshakes and the CLI (ADR 0033, "Authentication plugins in requests"; ADR 0034, "Permissions",
"Secrets").

## Design decisions

- Read first: ADRs 0013, 0033, 0034, M9-40, M9-43, M9-46, `src/Yaapic.Core/Auth/IAuthMethod.cs`, `RequestAuthenticator.cs`,
  `OAuth2/OAuth2AuthMethod.cs` (a pending auth applied at send time), `src/Yaapic.Core/Http/ResolvedAuth.cs`, `ResolvedRequest.cs`,
  `RequestResolver` (how OAuth 2.0 fields are resolved), `src/Yaapic.Core/CodeGeneration/CodeRequestFactory`.
- Resolution: `ResolvedAuth` gains `ResolvedPluginAuth? Plugin` (`ResolvedPluginAuth(string PluginId, string MethodId,
  IReadOnlyList<KeyValueEntry> Fields)`, values with `{{variables}}` substituted and unresolved names added to the request's
  `Unresolved` list as for other auth fields); `RequestResolver` sets `PendingAuth` for `AuthKind.Plugin`.
- `src/Yaapic.Core/Plugins/Adapters/PluginAuthMethod.cs` (`IAuthMethod`, `Kind = AuthKind.Plugin`): constructor
  `(IPluginContributions contributions, PluginCallRunner calls)`.
  - `contributions.FindAuthMethod` null -> `AuthenticationResult.Fail("The plugin {0} that signs this request is not installed or not
    enabled.")`.
  - Input JSON: `{ "request": { "method", "url", "headers": [{ "name", "value" }], "body": "..." | null, "bodyTruncated": bool },
    "fields": { "<name>": "<value>" } }`; the body is the resolved text body when it is text and at most 1 MiB (`bodyTruncated` true
    when longer, `body` null for multipart and file bodies). Manifest fields missing from the request get their manifest default;
    extra saved fields are passed too.
  - Output: `{ "headers": [{ "name", "value" }], "query": [{ "name", "value" }] }` or `{ "error": "..." }`. Headers replace any
    header of the same name (case-insensitive), in order; query pairs are appended to the URL, percent-encoded with the same helper the
    API-key-in-query auth uses. Header names must be valid tokens and values must not contain CR or LF ("The plugin returned an
    invalid header: {0}.").
  - Failure or `error` -> `AuthenticationResult.Fail("The plugin {0} could not sign the request: {1}")` (redacted by the runner).
  - Respects the send's cancellation token.
- `RequestAuthenticator.CreateDefault` gains an optional `IAuthMethod? pluginMethod` added to the list when not null (composition
  passes it, M9-52).
- Protocol handshakes (ADR 0024) need no change: they already go through `IRequestAuthenticator`. Digest remains the only refused kind
  there.
- Code generation: `CodeRequestFactory` sets `AuthNote` "Signed by the plugin {0}; not reproduced." for plugin auth.
- Locked vault: the "Vault is locked" warning (ADR 0010, M3-56) also checks plugin field values.

## Out of scope

The Auth tab (M9-51), composition (M9-52), CLI options (M9-53).

## Acceptance criteria

- [ ] Tests with `FakePluginRuntime` and a fake transport: a send with plugin auth gets the returned headers (replacing an existing one)
  and query pairs; field defaults and extra fields reach the plugin; body passed, truncated and null cases; missing or disabled plugin;
  plugin `error`; invalid header name and CR/LF value refused; unresolved field variable reported; a WebSocket handshake through
  `IRequestAuthenticator` is signed; the code generation note; the locked-vault warning for a secret used in a field.
- [ ] Strings in both language files; architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(core): sign requests with plugin authentication methods`
