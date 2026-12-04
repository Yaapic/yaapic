# M9-85: Avalonia: AI settings window

Status: todo
Platform: unix
Depends on: M9-81, M9-82

## Goal

`AiSettingsWindow`, the Avalonia rendering of `AiSettingsViewModel`, matching the WinUI dialog of M9-82.

## Design decisions

- Read first: M9-82 (sections, consent dialog), M9-76, M9-77; `src/Yaapic.App.Avalonia/Views/VaultWindow.axaml(.cs)` and
  `FolderSettingsWindow.axaml` (window dialog pattern, owner, token styles), the Avalonia dialog service.
- `Views/AiSettingsWindow.axaml(.cs)`: the same six sections; `ComboBox` presets, editable model `AutoCompleteBox` over `Models`,
  `TextBox` with `PasswordChar` and a reveal toggle for the key, `NumericUpDown` for limits, `ToggleSwitch` for the preview option. The
  consent confirmation uses a scrollable text area (max height 360).
- Compiled bindings; code-behind forwards events only.

## Out of scope

The panel (M9-86).

## Acceptance criteria

- [ ] AOT publish of `Yaapic.App.Avalonia` for the host RID: 0 IL2xxx/IL3xxx warnings; the exe starts and exits cleanly.
- [ ] Runtime check on macOS or Linux (same steps as M9-82); if not possible, say so in Notes and tick only the build and AOT items.
- [ ] 0 warnings, all tests green.

## Suggested commit message

`feat(avalonia): add the AI settings window`
