# M7-08: Core: protocol target resolution

Status: todo
Platform: any
Depends on: M7-06

## Goal

Turn a protocol request into the target a connector needs: final URL, headers with authentication, timeout and the unresolved
variable names (ADR 0024, "Variables", "Authentication").

## Design decisions

- Read first: ADRs 0024, 0026, 0027; `src/Yaapic.Core/Http/RequestResolver.cs`, `ResolvedRequest.cs`, `RequestSender.cs` (how
  `IRequestAuthenticator` is called and how its failure is reported), `src/Yaapic.Core/Auth/IRequestAuthenticator.cs`.
- `src/Yaapic.Core/Realtime/ProtocolTarget.cs`: `ProtocolTarget(Uri Url, IReadOnlyList<KeyValueEntry> Headers, TimeSpan ConnectTimeout,
  IReadOnlyList<string> Unresolved)`.
- `ProtocolTargetResolver` (static class, one async method):
  `Task<ProtocolTargetResult> ResolveAsync(HttpRequestDefinition request, IVariableSource variables, IRequestAuthenticator authenticator,
  CancellationToken ct)`. `ProtocolTargetResult` is `Ok(ProtocolTarget)` or `Failed(string Error)` (a small record with
  `ProtocolTarget? Target` and `string? Error`).
  1. Refuses `Http` (`ArgumentException`) and `Mqtt` (MQTT builds its own target in M7-25).
  2. `Auth.Kind == Digest` -> `Failed(Strings.ProtocolDigestUnsupported(protocolName))` ("Digest authentication is not supported for {0}
     requests.").
  3. Resolves through `RequestResolver.Resolve(request with { Method = Get, Body = None }, variables)` (POST for gRPC) so params, headers,
     static auth and `PendingAuth` behave as for HTTP; then `authenticator.AuthenticateAsync`; an authentication failure becomes
     `Failed(message)`.
  4. URL scheme rules (case-insensitive), applied to the resolved URL: WebSocket `ws`/`wss` kept, `http`->`ws`, `https`->`wss`; SSE
     `http`/`https` only; Socket.IO `http`/`https`/`ws`/`wss` kept (M7-24 builds the Engine.IO URL); gRPC `http`/`https` kept,
     `grpc`->`http`, `grpcs`->`https`. A missing scheme gets the protocol's plain default (`ws`, `http`, `http`, `http`). Anything else,
     or an URL that does not parse as absolute, fails with `Strings.ProtocolInvalidUrl(url, protocolName)` ("{0} is not a valid {1} URL.").
  5. `ConnectTimeout` = `Settings.TimeoutSeconds` seconds, or 30 s when 0.
- `protocolName` is `RequestProtocol.DisplayName()` (M7-06).
- Strings (EN and FR): the two above.

## Out of scope

Connectors, sessions, MQTT URLs (M7-25).

## Acceptance criteria

- [ ] Tests in `Yaapic.Core.Tests/Realtime/`: scheme conversions for each protocol; missing scheme; invalid URL; query params appended;
  headers and Basic/Bearer/API key (header and query) applied; a fake authenticator adding a header is used and its failure reported;
  Digest refused; unresolved names collected; timeout default and explicit; `Http` and `Mqtt` refused.
- [ ] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(core): resolve protocol request targets`
