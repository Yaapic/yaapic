# M6-95: WinUI: always-visible Save bar and unsaved indicators in the Mock servers view

Status: done
Platform: windows
Depends on: M6-94

## Goal

In the WinUI Mock servers view, Save and Revert are always on screen (no scrolling), enabled only with unsaved edits, and the server
and the edited routes show an unsaved dot, bound to the members of M6-94.

## Design decisions

- Read first: M6-94 (members, close and selection decisions), M6-90 (current route editor), M6-78 (layout at 900 x 600),
  `src/Yaapic.App.WinUI/Views/MockServersView.xaml(.cs)`, the unsaved dot of `Views/RequestEditorView.xaml` (6 x 6 `Ellipse`,
  `YaapicAccentFillBrush`, accessible name `Strings.CommonUnsavedChanges`, `VisibilityMap.WhenTrue(IsDirty)`), `p:VisibilityMap`.
- Middle column (`<Grid Grid.Column="1">`): give it two rows, `*` and `Auto`. Row 0 is the existing `ScrollViewer`; its inner padding
  becomes `16,16,16,16` (the 48 px bottom padding only made room for the error overlay, which moves into the bar).
- Row 1, the **action bar**: a `Border` with a 1 px top border (`YaapicBorderDefaultBrush`), padding `16,8`, background
  `YaapicSurfaceBaseBrush` or the surface brush the view already uses, `Visibility` = `WhenNotNull(ViewModel.SelectedServer)`. Content,
  top to bottom:
  - a horizontal row: Save (`AccentButtonStyle`, `SaveCommand`, MinWidth 96), Revert (`RevertCommand`, MinWidth 96; now disabled when
    clean, M6-94), then the unsaved dot and a `TextBlock` `Strings.CommonUnsavedChanges` in the secondary text brush, both visible only
    when `ViewModel.IsDirty`; the text box gets `AutomationProperties.LiveSetting="Polite"` so screen readers hear the change;
  - the `ValidationErrors` `ItemsControl` (moved here from grid row 5, unchanged bindings) inside a `ScrollViewer` with `MaxHeight="96"`;
  - the `ViewModel.Error` `TextBlock` (moved here from the bottom overlay, unchanged bindings and live setting).
  Remove the old grid row 5 ("Save, revert, errors") and its `RowDefinition`.
- Servers list item template: after the name `TextBlock`, a 6 x 6 accent `Ellipse` bound to `IsDirty` of `MockServerItemViewModel`
  (add a column; the port stays last), accessible name `Strings.CommonUnsavedChanges`.
- Routes list item template: a 6 x 6 accent `Ellipse` bound to `IsModified`, in a new `Auto` column after the path (before the status),
  same accessible name. Keep the column widths of M6-90 so the row does not scroll horizontally at 900 x 600.
- No Ctrl+S accelerator here: the shell owns Ctrl+S for request tabs; a shortcut is a separate decision.
- Code-behind unchanged unless a moved element was referenced by name (check `x:Name` uses).

## Out of scope

Avalonia (M6-96), docs (M6-93), Ctrl+S.

## Acceptance criteria

- [x] AOT publish of `Yaapic.App.WinUI` (`win-x64`): 0 IL2xxx/IL3xxx warnings; the exe starts.
- [ ] Manual smoke on the published exe at 900 x 600 (record each item PASS / not run in Notes): select a server with several routes;
  Save and Revert are visible without scrolling, both disabled; change a route status: the bar shows the dot and "Unsaved changes",
  Save and Revert enable, the server row and that route row show a dot, other routes do not; add a route: it shows a dot; Save: all dots
  and the text disappear, both buttons disable; edit again and Revert: same; a save with an invalid path shows the error in the bar
  without scrolling; select another server while dirty: the existing prompt appears; close Yaapic while dirty: the prompt appears on the
  Mock servers view; dark and light look right.
- [x] 0 warnings, all tests green.

## Suggested commit message

`feat(winui): keep mock Save visible and show unsaved edits`

## Notes

- AOT publish: no IL2xxx/IL3xxx warnings; the exe starts and stays alive.
- Manual smoke at 900 x 600 (selection, dirty dots, Save/Revert, error bar, prompts, themes): not run (no UI automation).
