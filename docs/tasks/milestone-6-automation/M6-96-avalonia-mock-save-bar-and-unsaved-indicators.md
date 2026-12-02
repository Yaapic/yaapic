# M6-96: Avalonia: always-visible Save bar and unsaved indicators in the Mock servers view

Status: todo
Platform: unix
Depends on: M6-91, M6-94, M6-95

## Goal

The Avalonia Mock servers view keeps Save and Revert always on screen and shows the unsaved dots, like the WinUI view of M6-95.

## Design decisions

- Read first: M6-95 (layout, order, what moves into the bar), M6-94 (members), M6-91 (same file, done before this card),
  `src/Yaapic.App.Avalonia/Views/MockServersView.axaml(.cs)` (the middle `ScrollViewer`, the "Save, revert, errors" block, the error
  `TextBlock`), the unsaved dot of `Views/RequestEditorView.axaml` (`Ellipse`, `YaapicAccentTextBrush`, accessible name
  `Strings.CommonUnsavedChanges`).
- Middle column: rows `*,Auto`; row 0 the existing `ScrollViewer`, row 1 the action bar (`Border`, 1 px top border, padding `16,8`,
  `IsVisible` when `SelectedServer` is not null) holding Save (`Classes="accent"`, `SaveCommand`), Revert (`RevertCommand`), the dot and
  `Strings.CommonUnsavedChanges` visible on `IsDirty`, then `ValidationErrors` in a `ScrollViewer` `MaxHeight="96"`, then `Error`.
  Remove the old "Save, revert, errors" block and its row; drop any bottom padding kept only for the error.
- Servers list template: dot bound to `IsDirty` after the name. Routes list template: dot bound to `IsModified` before the status.
- Compiled bindings (`x:DataType` already set on the templates); code-behind forwards events only.

## Out of scope

Docs (M6-93), Ctrl+S.

## Acceptance criteria

- [ ] AOT publish of `Yaapic.App.Avalonia` for the host RID: 0 IL2xxx/IL3xxx warnings; the exe starts and exits cleanly.
- [ ] Runtime smoke on macOS or Linux as in M6-95 (bar visible without scrolling, buttons enabled only when dirty, server and route
  dots, cleared by Save and Revert, close prompt); if not possible, say so in Notes and tick only the build and AOT items.
- [ ] 0 warnings, all tests green.

## Suggested commit message

`feat(avalonia): keep mock Save visible and show unsaved edits`
