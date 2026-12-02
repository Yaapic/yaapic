# M6-90: WinUI: route conditions in the Mock servers view

Status: done
Platform: windows
Depends on: M6-89

## Goal

Show and edit the conditions of the selected route in the WinUI Mock servers view, bound to the members of M6-89.

## Design decisions

- Read first: ADR 0028, M6-47 and M6-78 (layout and the column widths fixed for 900 x 600), M6-89 (members and strings),
  `src/Yaapic.App.WinUI/Views/MockServersView.xaml(.cs)` (route editor: path hint, headers `KeyValueEditorView`, body, template hint,
  `IssueText`), `Views/KeyValueEditorView.xaml` (row look: checkbox, text boxes, delete button), `p:ListMap`, `p:VisibilityMap`.
- `MockServersView.xaml`, route editor, **between the headers editor and the body**:
  - a header row: `TextBlock` `Strings.MockConditions` (`YaapicBodyStrongTextStyle`) and an **Add condition** button
    (`AddConditionCommand`);
  - an `ItemsControl` over `SelectedRoute.Conditions` (through `ListMap` like the other lists); each row is a 5-column `Grid`:
    enabled `CheckBox` (accessible name `Strings.MockConditions`), source `ComboBox` (`Sources`, `DisplayMemberPath="Label"`,
    `SelectedValuePath="Value"`, `SelectedValue` two-way to `Source`, width 130), name `TextBox` (`PlaceholderText` = `NamePlaceholder`,
    fills), operator `ComboBox` (`Operators`, same pattern, width 140), value `TextBox` (`PlaceholderText` = `Strings.MockConditionValue`,
    fills, `Visibility` = `UsesValue`), delete button (trash icon as in `KeyValueEditorView`, tooltip and accessible name
    `Strings.MockDeleteCondition`, command `DeleteConditionCommand` with the row as parameter). Under each row, `ErrorText` in the danger
    brush, collapsed when empty;
  - `Strings.MockConditionsHint` in the caption style under the list.
- Routes list: after the status, show `ConditionsSummary` in the secondary text brush when not empty, so routes with conditions are
  visible at a glance.
- Code-behind forwards events only. If `x:Bind` cannot reach the row command from the item template, use the existing pattern of the
  other lists in this view (a click handler forwarding to the view model) and say so in Notes.
- At 900 x 600 the route editor already scrolls vertically; the condition row must not force horizontal scrolling (the two text boxes
  shrink; give them `MinWidth="80"`).

## Out of scope

Avalonia (M6-91), docs (M6-93).

## Acceptance criteria

- [x] AOT publish of `Yaapic.App.WinUI`: 0 IL2xxx/IL3xxx warnings; the exe starts.
- [ ] Manual smoke on the published exe (record each item PASS / not run in Notes): add route `GET /me` 200 with condition header
  `Authorization` equals `Bearer test-token`, then route `GET /me` 403 without condition; save, start; from a Yaapic request tab send
  `GET http://127.0.0.1:<port>/me` with and without the header: 200 then 403, and the log shows the route names; the value box hides for
  "is present"; a bad regex shows the live error and Save shows the validation error; the routes list shows "1 condition(s)"; dark and
  light look right.
- [x] 0 warnings, all tests green.

## Suggested commit message

`feat(winui): edit mock route conditions`

## Notes

- Row commands: the delete button and the source/operator combo boxes use click/selection handlers in the code-behind (Tag = row view
  model), like the method combo box, because the choices are copied per row for Native AOT.
- AOT publish (`win-x64`): 0 warnings; the exe starts and stays alive. Smoke items (add routes, send requests, regex error, dark/light
  look, "1 condition(s)" summary): not run (no UI automation available in this session).
