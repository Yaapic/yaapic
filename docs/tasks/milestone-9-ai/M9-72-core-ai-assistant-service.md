# M9-72: Core: AI assistant service and conversation

Status: done
Platform: any
Depends on: M9-63, M9-65, M9-68, M9-69

## Goal

`AiAssistantService` and `AiConversation`: the only path from the UI to a provider. It enforces readiness, prepares the preview, sends
exactly the previewed object, streams, cancels, counts tokens and cost, and parses the finished answer (ADR 0035, "Conversation",
"Errors"; ADR 0036).

## Design decisions

- Read first: ADR 0035, ADR 0036; M9-63 (`AiReadiness`), M9-65 (`AiKeyStore`), M9-68 (`AiOutboundPreview`), M9-69 (parser).
- `src/Yaapic.Core/Ai/`:
  - `AiNotReadyException(AiReadinessState State)` with a localised message per state ("The AI assistant is off for this workspace.",
    "Unlock the vault to use the AI assistant.", ...).
  - `AiChatEntry` (mutable class, raises `Changed`): `AiRole? Role` (null for a system line), `string Text`, `AiEntryState` (`Streaming`,
    `Done`, `Stopped`, `Failed`), `IReadOnlyList<AiAnswerSegment> Segments` (set when done or stopped), `AiProviderException? Error`,
    `int? InputTokens`, `int? OutputTokens`, `AiStopReason? StopReason`.
  - `AiConversation`: `ObservableCollection`-free list `IReadOnlyList<AiChatEntry> Entries`, event `EntriesChanged`,
    `IReadOnlyList<AiMessage> HistoryForNextTurn()` (last 20 user/assistant messages of `Done` or `Stopped` entries; when older ones
    are dropped, a system line "Older messages are no longer sent." is added once), `TotalInputTokens`, `TotalOutputTokens`, `Clear()`.
  - `AiCost.Estimate(int? input, int? output, decimal? inPrice, decimal? outPrice) -> decimal?` (null unless both prices and both counts).
  - `AiAssistantService`, constructor `(IAiSettingsStore settings, AiKeyStore keys, ISecretVault vault, IAiProviderFactory providers,
    TimeProvider time)`:
    - `Task<AiSettings> ReloadSettingsAsync(ct)`, `AiSettings Settings`, `AiReadinessState Readiness` (recomputed on reload and on
      `vault.StateChanged`), event `ReadinessChanged`.
    - `AiOutboundPreview Prepare(AiConversation c, AiTask task, string userText, IReadOnlyList<AiContextPart> parts, ScriptLanguage
      language, string uiLanguageName)`: throws `AiNotReadyException` unless `Ready`; never calls a provider.
    - `bool MustPreview(AiConversation c)`: `Settings.PreviewEachMessage` or no user entry yet.
    - `Task SendAsync(AiConversation c, AiOutboundPreview preview, ScriptLanguage language, ScriptPhase phase, CancellationToken ct)`:
      re-checks readiness; throws `InvalidOperationException` when a call is in flight (`IsBusy`); adds the user entry (text =
      the user text, not the context) and a `Streaming` assistant entry; creates the provider through the factory with the key from
      `AiKeyStore`; sends `preview.ToRequest(Settings.MaxOutputTokens)`; appends deltas; records usage; on completion parses segments
      (`AiProposalParser`) and sets `Done`; on `OperationCanceledException` sets `Stopped` (segments parsed from the partial text); on
      `AiProviderException` sets `Failed` with the error and adds nothing else. Never retries.
    - `Task<IReadOnlyList<string>> ListModelsAsync(AiSettings draft, string? key, ct)` and `Task TestConnectionAsync(draft, key, ct)`
      (one-token chat "ping" with `max_tokens` 16): for the settings screen; they require a valid draft (validator) but **not** `Enabled`
      (the user clicks them explicitly, ADR 0036 "No background traffic").
- Events are raised on the caller's thread; the view model marshals.

## Out of scope

Choosing context per feature (M9-73, M9-74), UI.

## Acceptance criteria

- [x] Tests with `FakeAiProvider` and in-memory stores: every not-ready state throws and the fake sees **zero** calls; `Prepare` makes no
  call; a send streams into the entry, records usage and parses a proposal; the sent request equals `preview.ToRequest` (excluded parts
  absent); busy guard; cancellation gives `Stopped` with partial text; each error kind gives `Failed` with no retry; history cap of 20
  with one system line; cost estimate; vault lock flips readiness and raises the event; list models and test connection work while
  disabled but valid.
- [x] Strings EN and FR; architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(core): add the AI assistant service`
