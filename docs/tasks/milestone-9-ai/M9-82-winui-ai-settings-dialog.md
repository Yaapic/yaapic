# M9-82: WinUI: AI settings dialog

Status: todo
Platform: windows
Depends on: M9-81

## Goal

`AiSettingsDialog`, the WinUI rendering of `AiSettingsViewModel` (M9-76, M9-77), with the consent prompt.

## Design decisions

- Read first: M9-76, M9-77, ADR 0036; `src/Yaapic.App.WinUI/Views/VaultDialog.xaml(.cs)` and `FolderSettingsDialog.xaml` (dialog
  layout, token styles), the WinUI dialog service (`ConfirmAsync` rendering).
- `Views/AiSettingsDialog.xaml(.cs)` (`ContentDialog`), opened by `SettingsRequested` and the palette entry. Sections:
  1. Status: "On for this workspace" / "Off for this workspace" with "Turn on" / "Turn off".
  2. Provider: preset `ComboBox`, base URL `TextBox`, model `ComboBox` (editable, `Models` items) with "Load models", busy ring.
  3. API key: `PasswordBox` (reveal button), "Save key", "Remove key", `KeyBlockedText` with "Open vault..."; hidden when not required.
  4. Limits and privacy: max output tokens (`NumberBox`), response excerpt KiB (`NumberBox`), "Show what will be sent before each
     message" (`ToggleSwitch`).
  5. Cost (optional): input and output price per million tokens.
  6. "Test connection" with the result text; `Errors` in the error brush; Save / Close.
- The consent text is long: the confirmation dialog uses a scrollable `TextBlock` (max height 360) with the bullet list.
- Code-behind forwards events only; compiled bindings (`x:Bind`).

## Out of scope

The panel (M9-83).

## Acceptance criteria

- [ ] AOT publish of `Yaapic.App.WinUI`: 0 IL2xxx/IL3xxx warnings; the exe starts.
- [ ] Runtime check: open the dialog on a fresh workspace (no `.yaapic/ai.json` created by opening), set an Ollama preset, load models
  against a local Ollama if available (else note it), turn on (consent shown), turn off; key field masked; Tab order and accessible
  names; record anything not run in Notes.
- [ ] 0 warnings, all tests green.

## Suggested commit message

`feat(winui): add the AI settings dialog`
