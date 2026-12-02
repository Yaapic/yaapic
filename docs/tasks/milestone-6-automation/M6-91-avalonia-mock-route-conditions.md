# M6-91: Avalonia: route conditions in the Mock servers view

Status: todo
Platform: unix
Depends on: M6-89, M6-90

## Goal

The Avalonia Mock servers view shows and edits route conditions like the WinUI view of M6-90.

## Design decisions

- Read first: M6-90 (controls, order, widths), M6-89 (members and strings), M6-54,
  `src/Yaapic.App.Avalonia/Views/MockServersView.axaml(.cs)` (route editor: headers `KeyValueEditorView`, body, template hint,
  `IssueText`), `Views/KeyValueEditorView.axaml` (row look and delete button).
- `MockServersView.axaml`, route editor, between the headers editor and the body: the **Conditions** header with **Add condition**, an
  `ItemsControl` over `Conditions` whose rows hold the enabled `CheckBox`, source `ComboBox` (`ItemsSource="{Binding Sources}"`,
  `DisplayMemberBinding="{Binding Label}"`, `SelectedValueBinding="{Binding Value}"`, `SelectedValue` two-way to `Source`), name `TextBox`
  (`Watermark` = `NamePlaceholder`), operator `ComboBox` (same pattern), value `TextBox` (`IsVisible` = `UsesValue`), delete button
  (`Command="{Binding $parent[ItemsControl].((vm:MockRouteViewModel)DataContext).DeleteConditionCommand}"` with the row as parameter, or
  the pattern the view already uses for row commands), the row `ErrorText` (danger brush, hidden when empty), then
  `Strings.MockConditionsHint`. Routes list: `ConditionsSummary` after the status.
- Compiled bindings (`x:DataType` on the item template); code-behind forwards events only.

## Out of scope

Docs (M6-93).

## Acceptance criteria

- [ ] AOT publish of `Yaapic.App.Avalonia` for the host RID: 0 IL2xxx/IL3xxx warnings; the exe starts and exits cleanly.
- [ ] Runtime smoke on macOS or Linux as in M6-90 (auth scenario 200/403, hidden value box, live regex error, summary); if not
  possible, say so in Notes and tick only the build and AOT items.
- [ ] 0 warnings, all tests green.

## Suggested commit message

`feat(avalonia): edit mock route conditions`
