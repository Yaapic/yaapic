# M6-89: ViewModel: route conditions editor

Status: todo
Platform: any
Depends on: M6-85

## Goal

Edit the conditions of the selected mock route in `MockRouteViewModel` (ADR 0028), with live errors and the new issue strings, so
the WinUI and Avalonia views (M6-90, M6-91) only bind.

## Design decisions

- Read first: ADR 0028, M6-35, M6-85, `src/Yaapic.ViewModels/Mocks/MockRouteViewModel.cs` (`Touch`, `Changed`, `ToRoute`),
  `MockServersViewModel.cs` (`DuplicateRoute`, `IssueLine`, the `Changed += ... Touch()` wiring), `src/Yaapic.ViewModels/Monitors/
  MonitorChoices.cs` (a labelled choice record), `src/Yaapic.Localization/strings.en.json`/`strings.fr.json` and the Localization tests
  (how `Strings.g.cs` is regenerated).
- `src/Yaapic.ViewModels/Mocks/MockConditionChoice.cs`: `public sealed record MockConditionChoice(string Value, string Label)`.
- `src/Yaapic.ViewModels/Mocks/MockConditionViewModel.cs` (`ObservableObject`): observable `Enabled`, `Source`, `Name`, `Operator`,
  `Value`; static `IReadOnlyList<MockConditionChoice> Sources` (the four sources with `Strings.MockConditionSource*` labels) and
  `Operators` (the seven operators with `Strings.MockConditionOp*` labels), in `MockConditionSources.All` / `MockConditionOperators.All`
  order; computed `bool UsesValue` (`MockConditionOperators.UsesValue(Operator)`), `string NamePlaceholder` (per source:
  `MockConditionNameQuery`, `...Header`, `...Body`, `...Param`), `string ErrorText` (live, recomputed on every change of an enabled
  condition, empty when disabled): `Strings.MockConditionRegexError(message)` when the operator is `regex` and
  `MockConditionRules.TryValidateRegex` fails, `Strings.MockConditionPathError` when the source is `body` with a non-empty name that
  `MockBodyPath.TryParse` rejects, else `""`. `MockCondition ToCondition()`; constructor from a `MockCondition`; `event EventHandler?
  Changed` raised on every edit (raise `PropertyChanged` for `UsesValue`, `NamePlaceholder`, `ErrorText` when their inputs change).
  An unknown source or operator from the file is kept as its raw string (the combo shows no selection, the save-time issue explains
  it) and returned unchanged by `ToCondition` until the user picks a choice.
- `MockRouteViewModel`: `ObservableCollection<MockConditionViewModel> Conditions` loaded from `route.Conditions`; each item's `Changed`
  and the collection's `CollectionChanged` call `Touch()`; `AddConditionCommand` adds `new MockCondition("header", "", "equals", "")`;
  `DeleteConditionCommand(MockConditionViewModel)`; `ToRoute()` sets `Conditions = [.. Conditions.Select(c => c.ToCondition())]` (with
  `with { }` or an object initializer). `DuplicateRoute` copies conditions through `ToRoute()` (check it; fix if it rebuilds the route
  field by field). `bool HasConditions` (for an "(n conditions)" hint in the routes list) and `string ConditionsSummary`
  (`Strings.MockConditionCount(n)` for n enabled conditions, empty when 0), both refreshed on change.
- `MockServersViewModel.IssueLine`: map `RouteConditionInvalid` -> `Strings.MockIssueRouteConditionInvalid`,
  `RouteConditionRegexInvalid` -> `Strings.MockIssueRouteConditionRegexInvalid` (make the switch exhaustive, keep the existing arms).
- Strings (EN and FR, regenerate `Strings.g.cs`): `mock.conditions` = "Conditions"; `mock.addCondition` = "Add condition";
  `mock.deleteCondition` = "Delete condition"; `mock.conditionsHint` = "All enabled conditions must match. Routes are tried in order:
  put a route with conditions before a fallback route without any."; `mock.conditionSourceQuery` = "Query parameter";
  `mock.conditionSourceHeader` = "Header"; `mock.conditionSourceBody` = "Body"; `mock.conditionSourceParam` = "Path parameter";
  `mock.conditionOpEquals` = "equals"; `mock.conditionOpNotEquals` = "does not equal"; `mock.conditionOpContains` = "contains";
  `mock.conditionOpNotContains` = "does not contain"; `mock.conditionOpRegex` = "matches regex"; `mock.conditionOpExists` = "is present";
  `mock.conditionOpMissing` = "is missing"; `mock.conditionNameQuery` = "Parameter name"; `mock.conditionNameHeader` = "Header name";
  `mock.conditionNameBody` = "JSON path, e.g. user.id (empty: whole body)"; `mock.conditionNameParam` = "Parameter name, e.g. id";
  `mock.conditionValue` = "Value"; `mock.conditionRegexError` = "Invalid regular expression: {0}"; `mock.conditionPathError` =
  "Invalid JSON path. Use user.id, items[0].sku or ['odd.key']."; `mock.conditionCount` = "{0} condition(s)";
  `mock.issueRouteConditionInvalid` = "A route condition is invalid: check its source, operator and name.";
  `mock.issueRouteConditionRegexInvalid` = "A route condition has an invalid regular expression."; French translations in the
  existing tone. Members are generated as `Strings.MockConditionSourceQuery`, `Strings.MockConditionOpNotEquals`... (use the
  generated names in code).

## Out of scope

Views (M6-90, M6-91), Core evaluation (M6-87).

## Acceptance criteria

- [ ] Tests in `Yaapic.ViewModels.Tests/Mocks/`: load a route with conditions; add, edit and delete a condition marks the server dirty
  and `Save` stores the conditions (`InMemoryMockServerStore`); `Revert` restores them; `UsesValue` false for `exists`/`missing`;
  `NamePlaceholder` follows the source; live `ErrorText` for a bad regex (contains the parser message) and a bad JSON path, cleared
  when fixed or disabled; saving a bad regex shows `MockIssueRouteConditionRegexInvalid` in `ValidationErrors` and the route
  `IssueText`, and stores nothing; duplicate copies the conditions; `ConditionsSummary`; an unknown operator from the store round-trips
  through `ToRoute` unchanged.
- [ ] Localization tests green (EN and FR keys match), architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(viewmodels): edit mock route conditions`
