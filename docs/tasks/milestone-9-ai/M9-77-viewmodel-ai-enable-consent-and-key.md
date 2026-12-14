# M9-77: ViewModel: turning the assistant on, consent and API key

Status: done
Platform: any
Depends on: M9-76

## Goal

The opt-in part of the AI settings: the enable switch guarded by the consent dialog, and the API key field stored in the vault
(ADR 0036, "Off by default, per-workspace opt-in", "API keys").

## Design decisions

- Read first: ADR 0036, ADR 0010; M9-65 (`AiKeyStore`); the vault view model (how the app asks to create or unlock the vault).
- Additions to `AiSettingsViewModel`:
  - `IsEnabled` (read-only display) with `TurnOnCommand` / `TurnOffCommand`. Turn on: validates the draft and that a model is set; when
    the key is required and missing, shows "Enter an API key first."; then shows the consent through `IDialogService.ConfirmAsync`
    (title "Turn on the AI assistant for this workspace?", body built by `AiConsentText.Build(host, isLoopback)`: what is sent (the list
    of ADR 0036), what is never sent, that previews come first, that the provider's retention policy applies or, for loopback, that
    data stays on this machine; buttons "Turn on" / "Cancel"). Accept saves `Enabled = true`, `ConsentVersion = 1`, `ConsentedAt = now`
    and reloads the service. Turn off saves `Enabled = false` (keeps everything else, no prompt).
  - Key: `KeyRequired` (false for OpenAI-compatible on loopback), `HasStoredKey`, `KeyText` (write-only entry, cleared after save),
    `SaveKeyCommand` (`AiKeyStore.SetAsync`), `RemoveKeyCommand` (confirmation "Remove the API key?"). When the vault is not created or
    locked, `KeyBlockedText` ("Create the vault to store an API key." / "Unlock the vault to change the API key.") and
    `OpenVaultCommand` raising the existing vault dialog request.
  - The key text is never exposed by a getter other than for the masked entry binding, and never put in an error string.
- `AiConsentText` lives in `src/Yaapic.ViewModels/Ai/` (localised, EN and FR).

## Out of scope

Views (M9-82, M9-85).

## Acceptance criteria

- [x] Tests: cancel consent leaves `Enabled` false and the file unchanged; accept stores enabled, version 1 and time from a fake
  `TimeProvider`; turn off keeps provider and key; key save, remove, required/not required by host; locked and missing vault texts;
  readiness of the service becomes `Ready` only after model, key and consent; consent text for a remote and a loopback host.
- [x] Strings EN and FR; architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(viewmodels): add AI opt-in, consent and key handling`
