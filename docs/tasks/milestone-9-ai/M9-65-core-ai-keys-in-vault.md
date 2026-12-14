# M9-65: Core: AI provider keys in the vault

Status: done
Platform: any
Depends on: M9-62

## Goal

Store and read the provider API keys in the workspace vault, never anywhere else (ADR 0036, "API keys").

## Design decisions

- Read first: ADR 0010 (vault, entry identity, "Implementation notes"), ADR 0036; `src/Yaapic.Core/Secrets/SecretOwnerKind.cs` (the
  `Certificate` kind added in M4 is the precedent), `ISecretVault`, the vault file reader (the `kind` is written as the enum name).
- `SecretOwnerKind.AiProvider` added at the end of the enum (file stays `version: 1`; an older Yaapic reading a vault with such an entry:
  check what the reader does with an unknown kind name and record it in Notes; if it refuses the whole file, make the old-reader case
  explicit in ADR 0036's accepted limits).
- `src/Yaapic.Core/Ai/AiKeyStore.cs`, constructor `(ISecretVault vault)`: `SecretRef For(AiProviderKind kind)` ->
  `(AiProvider, Guid.Empty, AiProviderIds.Id(kind))`; `bool TryGet(kind, out string key)` (false when locked or missing);
  `Task SetAsync(kind, string key, ct)` (trims; empty means remove); `Task RemoveAsync(kind, ct)`; `bool HasKey(kind)`.
  `VaultException` propagates (locked or missing vault).
- Because the key is a vault value, `SecretRedactor` already masks it everywhere (keys of 4 characters or more): a test proves it.
- Variable editors and the vault UI list only their own kinds: check that nothing enumerates entries by kind in a way that would show
  `AiProvider` entries (fix it if it does).

## Out of scope

Settings UI (M9-78).

## Acceptance criteria

- [x] Tests with the in-memory vault double: set, get, overwrite, empty removes, remove, locked vault `TryGet` false and `SetAsync`
  throws `VaultException`; keys of the two kinds are independent; `SecretRedactor` masks a stored key in a text; the vault file round
  trip keeps an `AiProvider` entry.
- [x] Architecture tests green, 0 warnings, XML docs, all tests green.

## Notes

An older reader skips an unknown `kind` entry with a load warning (file not refused); recorded in ADR 0036's accepted limits.

## Suggested commit message

`feat(core): keep AI provider keys in the vault`
