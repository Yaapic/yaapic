# M9-76: ViewModel: AI settings

Status: done
Platform: any
Depends on: M9-64, M9-72

## Goal

`AiSettingsViewModel`: provider choice, URL, model (with "Load models"), limits, prices, preview option, and "Test connection", for the
AI settings dialog (ADR 0036). Turning the assistant on and the key are M9-77.

## Design decisions

- Read first: ADR 0036; M9-63 (`AiSettings`, presets, validator), M9-72 (`ListModelsAsync`, `TestConnectionAsync`);
  `src/Yaapic.ViewModels/Settings/SettingsViewModel.cs` (load/save pattern, error message), `ContextProgress.cs` (UI marshalling).
- `src/Yaapic.ViewModels/Ai/AiSettingsViewModel.cs`, constructor `(AiAssistantService service, IAiSettingsStore store, AiKeyStore keys,
  IDialogService dialogs)`:
  - `LoadAsync(ct)` fills the draft from the store; `Presets` (M9-63) and `SelectedPreset` (picking one sets provider and base URL;
    editing the URL by hand selects "Custom"); `Provider`, `BaseUrl`, `Model`, `Models` (list), `MaxOutputTokens`,
    `ResponseExcerptKilobytes` (0 to 64, stored as bytes), `PreviewEachMessage`, `InputPrice`, `OutputPrice` (text boxes parsed with
    the invariant and current culture; empty = null).
  - `Errors` (validator output, live), `CanSave`.
  - `LoadModelsCommand` (async, cancellable, busy flag): calls `ListModelsAsync` with the draft and the key typed or stored; fills
    `Models`; error text from the exception kind ("The provider refused the key.", "Model list not available: {0}"...).
  - `TestConnectionCommand`: `TestConnectionAsync`; `TestResult` text "Connected: {model} answered." or the error.
  - Both commands show, before the first call of the dialog session, the host that will be contacted: `ConfirmAsync("Contact {host}?",
    "This sends a short test message (no workspace data).")`.
  - `SaveCommand`: validates, saves the settings (keeps `Enabled` and consent as loaded), calls `service.ReloadSettingsAsync`.
- No network call in `LoadAsync`, in property setters, or when the dialog opens.

## Out of scope

Enable/consent and key fields (M9-77), views.

## Acceptance criteria

- [x] Tests in `Yaapic.ViewModels.Tests/Ai/` with `FakeAiProvider`, the in-memory store and `FakeDialogService`: load and save round
  trip; preset selection and "Custom"; validation errors block save; `http://example.com` refused; load models fills the list; test
  connection result texts for success and three error kinds; declining the confirmation makes no call; opening and editing make zero
  provider calls.
- [x] Strings EN and FR; architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(viewmodels): add the AI settings view model`
