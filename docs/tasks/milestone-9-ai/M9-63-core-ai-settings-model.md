# M9-63: Core: AI settings model and readiness

Status: todo
Platform: any
Depends on: M9-62

## Goal

The per-workspace AI settings, their store port, validation, and the single readiness rule that gates every provider call (ADR 0036,
"Off by default, per-workspace opt-in").

## Design decisions

- Read first: ADR 0036; `src/Yaapic.Core/Preferences/UserPreferences.cs` (`IPreferencesStore` contract: defaults on missing or
  unreadable), `src/Yaapic.Core/Updates/UpdateSettings.cs`.
- `src/Yaapic.Core/Ai/AiSettings.cs`: `sealed record AiSettings` with the ADR fields and defaults: `Enabled` false, `ConsentVersion` 0,
  `ConsentedAt` null, `Provider` `Anthropic`, `BaseUrl` null (the provider default is used), `Model` "", `MaxOutputTokens` 4096,
  `ResponseExcerptBytes` 8192, `PreviewEachMessage` true, `InputPricePerMillion` / `OutputPricePerMillion` null. `static Default`.
  `const int CurrentConsentVersion = 1`.
- `AiProviderDefaults` static: default base URL per kind (`https://api.anthropic.com`, `https://api.openai.com/v1`) and the presets list
  `AiProviderPreset(string Name, AiProviderKind Kind, string BaseUrl)` (Anthropic, OpenAI, Ollama, LM Studio, Custom).
- `AiSettingsValidator.Validate(AiSettings) -> IReadOnlyList<string>` errors (EN/FR strings): base URL absolute `https`, or `http` on a
  loopback host only ("Use https for a remote provider."); `MaxOutputTokens` 256 to 64000; `ResponseExcerptBytes` 0 to 65536; prices
  null or >= 0; model not empty when enabled ("Choose a model.").
- `AiSettings.EffectiveBaseUrl` (the set URL or the kind default) and `bool IsLoopback`.
- `IAiSettingsStore`: `Task<AiSettings> LoadAsync(ct)` (defaults on missing, unreadable or unknown version; never throws for those),
  `Task SaveAsync(AiSettings, ct)` (`StorageException` on write failure).
- `AiReadiness` static: `AiReadinessState Evaluate(AiSettings settings, bool keyRequired, bool hasKey, VaultState vault)` ->
  `Off`, `NeedsConsent`, `NeedsModel`, `NeedsKey`, `VaultLocked`, `Invalid`, `Ready` (first failing rule wins, in that order);
  `keyRequired` is false only for `OpenAiCompatible` on a loopback host.
- `Yaapic.TestDoubles`: `InMemoryAiSettingsStore`.

## Out of scope

The file store (M9-64), the key store (M9-65).

## Acceptance criteria

- [ ] Tests: defaults are off; validator accepts `https` remote, `http://localhost:11434/v1`, `http://127.0.0.1`, `http://[::1]` and
  rejects `http://example.com`, relative URLs, out-of-range numbers, negative prices; `Evaluate` returns each state, in order; a consent
  version lower than current is `NeedsConsent`.
- [ ] Strings EN and FR for the validation messages; architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(core): add the AI settings and readiness rule`
