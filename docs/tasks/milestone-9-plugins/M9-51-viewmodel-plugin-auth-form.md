# M9-51: ViewModel: plugin authentication in the Auth tab

Status: done
Platform: any
Depends on: M9-46, M9-47

## Goal

The request editor's Auth tab offers the enabled plugin auth methods and edits their fields with a form generated from the manifest
(ADR 0033, "Authentication plugins in requests").

## Design decisions

- Read first: ADR 0033, M9-43, M9-46, M9-47, `src/Yaapic.ViewModels/Requests/RequestEditorViewModel.cs` (auth kind choices, OAuth 2.0
  and JWT sub view models, dirty tracking, `UsesLockedSecret`), the key/value editor's secret masking (M3-46).
- Auth kind choices become `AuthChoiceViewModel` items (if the editor uses a plain enum list today, wrap it): built-in kinds as today,
  then one item per `IPluginContributions.AuthMethods` entry with text "{method name} ({plugin name})" and `IsPlugin = true`; the
  list refreshes on `Changed` (marshalled) without changing the request.
- `src/Yaapic.ViewModels/Requests/PluginAuthViewModel.cs`: `PluginId`, `MethodId`, `IsAvailable`, `UnavailableText` ("The plugin {0}
  that signs this request is not installed or not enabled."), `Fields` (`PluginAuthFieldViewModel`: `Name`, `Label`, `Kind`, `Value`
  (two-way, marks the editor dirty), `Choices`, `IsSecret` with `IsRevealed`/`RevealCommand`, `IsMultiline`, `IsChoice`).
  - Choosing a plugin method creates the fields from the manifest with their defaults; switching to another kind and back within the
    same editor session restores the typed values.
  - Opening a request whose plugin method is available: fields in manifest order with the saved values; saved fields unknown to the
    manifest are kept (not shown) and saved back.
  - Opening a request whose plugin method is not available: an extra choice "Unavailable: {pluginId}/{methodId}" is selected,
    `IsAvailable` false, fields shown as plain text rows from the saved values (labels = names), still editable and saved.
  - Saving writes `RequestAuth.Plugin` with the fields in manifest order, then the unknown ones.
- `UsesLockedSecret` also looks at plugin field values (M9-47 adds the check in Core; the view model passes them).
- Strings (EN and FR): the unavailable texts, "Reveal", "Hide".

## Out of scope

The views (M9-55, M9-57).

## Acceptance criteria

- [x] Tests in `Yaapic.ViewModels.Tests` with a contributions double: choices list built-ins then plugin methods and refreshes on
  `Changed`; choosing a method creates fields with defaults and marks dirty; values round trip through save and reopen; unknown saved
  fields kept; unavailable plugin case (choice text, plain rows, save keeps values); secret reveal toggles; choice field limited to its
  choices; locked-vault warning for a secret variable in a field.
- [x] Localization tests green; architecture tests green; 0 warnings, XML docs, all tests green; both apps still build.

## Suggested commit message

`feat(viewmodels): edit plugin authentication in the Auth tab`
