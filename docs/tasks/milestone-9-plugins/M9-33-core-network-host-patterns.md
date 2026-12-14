# M9-33: Core: network host patterns and permission policy

Status: done
Platform: any
Depends on: M9-31

## Goal

The pure rules that decide whether a plugin may reach a URL: host pattern parsing and matching, and the per-call check (ADR 0034,
"Permissions"). Everything else about plugins builds on these.

## Design decisions

- Read first: ADR 0034 ("Permissions"), `src/Yaapic.Core/Mocks/` (an example of small pure Core types with exhaustive tests).
- `src/Yaapic.Core/Plugins/Permissions/`:
  - `HostPattern` (sealed record): `string Text` (normalised), `string Host` (lower-case ASCII after `IdnMapping.GetAscii`, without
    the `*.`), `bool IsWildcard`, `int? Port`, `bool IsIpLiteral`. `static bool TryParse(string text, out HostPattern? pattern,
    out string? error)`. Accepts `host`, `host:port` (1..65535), `*.domain`, IPv4 literals, bracketed IPv6 literals with an optional
    port. Errors (EN and FR strings): bare `*` or empty -> "A host pattern cannot be empty or '*'."; a `*` anywhere but a leading
    `*.` -> "A wildcard is allowed only as the first label: {0}."; `*.` followed by fewer than two labels -> "A wildcard needs at
    least two labels after it: {0}."; a scheme, path, query, `@` or space -> "Write only a host name, without scheme or path: {0}.";
    a bad port -> "Invalid port in {0}."; a label over 63 characters, a host over 253, or an IDN that does not map -> "Invalid host
    name: {0}.".
  - `bool Matches(string host, int port)`: case-insensitive on the IDN-mapped host; a wildcard matches any host ending in `.` +
    `Host` (any depth) but not `Host` itself; a pattern with a port matches only that port; without a port, any port.
  - `PluginNetworkPolicy` (sealed class): constructor `(IReadOnlyList<HostPattern> granted)`;
    `PluginNetworkDecision Check(string url)` -> `Allowed`, or `Denied(string reason)` with reasons (strings): not absolute ->
    "The URL must be absolute: {0}."; scheme not `https` (and not `http` to `localhost`, `127.0.0.1`, `[::1]`) -> "Only https is
    allowed: {0}."; no granted pattern matches -> "The plugin is not allowed to reach {0}." (`{0}` = host[:port]).
    `PluginNetworkDecision(bool IsAllowed, string? Reason)` with `Allowed` and `Denied(reason)` factories.
  - `PluginNetworkPolicy.None` (no pattern: denies everything).
  - `static IReadOnlyList<string> NewHosts(IReadOnlyList<string> declared, IReadOnlyList<string> granted)`: declared patterns whose
    normalised text is not granted, in declared order (used by the consent dialog and by the `NeedsReview` rule).
- Limit: at most 20 patterns; the manifest parser (M9-34) reports more as "At most 20 network hosts are allowed.".

## Out of scope

The manifest (M9-34), the HTTP call itself (M9-40).

## Acceptance criteria

- [x] Tests in `Yaapic.Core.Tests/Plugins/HostPatternTests.cs` and `PluginNetworkPolicyTests.cs`: every accepted form and every
  error; IDN (`bücher.example` matches `xn--bcher-kva.example`); case; wildcard matches `a.api.example.com` and
  `a.b.api.example.com` but not `api.example.com` or `evilapi.example.com`; port rules; `http` refused except the three loopback hosts;
  relative URL refused; `NewHosts` order and normalisation (`API.example.com` equals `api.example.com`).
- [x] Strings in both language files, `Strings.g.cs` regenerated; architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(core): add plugin network host patterns and policy`
