# M9-46: Domain and YAML: plugin authentication

Status: todo
Platform: any
Depends on: M9-30

## Goal

A request can say "signed by plugin X, method Y, with these field values", and the request file keeps it (ADR 0033, "Authentication
plugins in requests").

## Design decisions

- Read first: ADR 0033, `src/Yaapic.Domain/Http/AuthKind.cs`, `RequestAuth.cs`, `OAuth2Settings.cs` (an optional settings record on
  `RequestAuth`), `src/Yaapic.Infrastructure/Storage/RequestFileDto.cs` (`AuthDto`), `RequestYamlSerializer.cs`, `OAuth2Mapper.cs`,
  `docs/file-format.md` ("auth").
- Domain: `AuthKind.Plugin` appended last ("Signed by a plugin authentication method."); `src/Yaapic.Domain/Http/PluginAuthSettings.cs`:
  `PluginAuthSettings(string PluginId, string MethodId, IReadOnlyList<KeyValueEntry> Fields)` (field names unique, order kept);
  `RequestAuth.Plugin { get; init; }` (`PluginAuthSettings?`, used when `Kind` is `Plugin`). Folders and collections do not have
  their own auth today: nothing to add there.
- YAML (still `version: 1`): `type: plugin` and a `plugin:` section with `id`, `method` and `fields` (a mapping, written in the order
  of `Fields`, values as strings; an empty mapping is written `{}`). Reading: missing `plugin:` section or empty `id`/`method` read as
  `RequestAuth.None` (no throw, like other malformed auth); unknown keys ignored. `PluginAuthMapper` next to `OAuth2Mapper`. An older
  Yaapic reads `type: plugin` as an unknown type (its existing behaviour: none).
- Everything that switches on `AuthKind` gets the new member: the resolver leaves `Plugin` pending (M9-47 resolves fields), built-in
  exporters treat it as not exportable (one warning per request, new string "Authentication {0} of {1} is not exported.", EN and
  FR, reused by M9-45; add it in whichever card runs first), the auth editor view model lists it only through
  M9-51; until then a `Plugin` request shows the auth kind "None" in the editor without losing its settings on save (round trip
  test). Search every `switch` over `AuthKind` and add the case; compiler warnings for non-exhaustive switches must stay at 0.

## Out of scope

Signing (M9-47), the Auth tab form (M9-51).

## Acceptance criteria

- [ ] Infrastructure tests: write and read back a request with plugin auth (fields order kept, `{{variables}}` kept); exact YAML text
  for one example; missing section and empty id read as none; unknown keys ignored.
- [ ] Domain and ViewModels tests: opening and saving a plugin-auth request in the editor keeps `RequestAuth.Plugin` unchanged.
- [ ] `docs/file-format.md` documents the `plugin` auth type. Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(domain): add plugin authentication to requests and the file format`
