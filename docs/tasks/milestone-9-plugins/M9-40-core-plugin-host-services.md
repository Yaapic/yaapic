# M9-40: Core: plugin host services (crypto, encoding, gated HTTP)

Status: todo
Platform: any
Depends on: M9-33, M9-38, M9-39

## Goal

The application side of a plugin call: hashing, HMAC, Base64, UUID, the clock, and `http.send` gated by the network policy and the
call limits (ADR 0033, "Plugin script API"; ADR 0034, "Permissions", "Limits").

## Design decisions

- Read first: ADR 0034, M9-33, M9-39, `src/Yaapic.Core/Http/IHttpTransport.cs`, `ResolvedRequest`, the transport call made by
  `ScriptedRequestSender` for `yaapic.sendRequest` (M3-13) as an example of a blocking send from an engine thread,
  `src/Yaapic.Core/Secrets/ISecretRedactor.cs`.
- `src/Yaapic.Core/Plugins/Runtime/PluginHost.cs` (sealed class, `IPluginHost`): constructor `(string pluginId, PluginCallKind kind,
  PluginNetworkPolicy policy, PluginLimits limits, IHttpTransport transport, TimeProvider time, CancellationToken ct)`. One instance
  per call (it counts the HTTP calls and knows the deadline = start + `limits.Timeout`).
  - `Hash`: `sha256` or `sha512` of the UTF-8 text, lower-case hex; other names -> "Unknown hash algorithm {0}.".
  - `Hmac`: `sha1`, `sha256`, `sha512`, UTF-8 key and data, hex or Base64.
  - `Base64Encode`/`Base64Decode`: UTF-8; invalid input -> "The text is not valid Base64.".
  - `NewUuid`: `Guid.NewGuid().ToString("D")`; `NowMilliseconds`: `time.GetUtcNow().ToUnixTimeMilliseconds()`.
  - `Send`: when `kind != Auth` -> "yaapic.http.send is only available to authentication methods."; past `MaxHttpCalls` -> "The
    plugin made more than {0} HTTP calls."; `policy.Check(url)` denied -> its reason; method one of GET, POST, PUT, PATCH, DELETE, HEAD,
    OPTIONS; builds a `ResolvedRequest` (no auth, `FollowRedirects = false`, timeout = remaining time rounded up to a second, at least
    1) and sends it through the transport synchronously on the engine thread; the body is read as text (UTF-8) up to
    `MaxHttpBodyBytes`, `Truncated` set beyond; a transport failure -> "The request to {0} failed: {1}.". No cookies and no client
    certificate are added (the plugin host uses a transport without the certificate provider: see composition, M9-52).
  - `PluginHostException` carries the message; the denied-host case also raises `Denied` (event or callback `Action<string>`
    passed in the constructor) so the caller can log a `warn` console line.
- `src/Yaapic.Core/Plugins/Runtime/PluginCallRunner.cs` (sealed class): constructor `(IPluginRuntime runtime, IHttpTransport transport,
  ISecretRedactor redactor, TimeProvider time, Action<ConsoleEntry, string> console)` (the console sink takes the entry and the
  origin `plugin:<id>`). `Task<PluginCallResult> RunAsync(PluginEntry plugin, PluginCallKind kind, string function, string inputJson,
  CancellationToken ct)`: builds the `PluginHost` (granted hosts from the approval, or the declared ones under `TrustWorkspace`), the
  `PluginCall` (source = UTF-8 entry file of the package), calls the runtime, redacts the console entries and the error, forwards
  each console entry to the sink, and on failure writes `warn` "The plugin {0} failed: {1}" (status texts for timeout, memory and
  unavailable engine). Every adapter (M9-44, M9-45, M9-47) goes through it.

## Out of scope

The engines (M9-41, M9-42), the adapters.

## Acceptance criteria

- [ ] Tests in `Yaapic.Core.Tests/Plugins/PluginHostTests.cs` with a fake transport and a manual clock: known SHA-256, SHA-512 and HMAC
  vectors (RFC 4231 case 2 for SHA-256 and SHA-512); Base64 round trip and invalid input; `Send` refused outside `Auth`; denied host
  (message and `Denied` raised, transport not called); `http` to a non-loopback host refused; the 11th call refused; redirect returned
  as is (`FollowRedirects` false on the request); body truncation at 5 MiB; timeout = remaining time; transport failure message.
- [ ] `PluginCallRunnerTests` with `FakePluginRuntime`: console entries redacted and forwarded with the origin; failure writes the
  `warn` line; the input reaches the runtime unchanged.
- [ ] Strings in both language files; architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(core): add the plugin host services`
