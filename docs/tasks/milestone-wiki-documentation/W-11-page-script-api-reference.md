# W-11: Wiki page Script API reference

Status: done
Platform: any
Depends on: W-03

## Goal

`docs/wiki/Script-API-Reference.md` (page 13): the `yaapic` namespace object by object, for JavaScript and Lua.

## Design decisions

Follow `docs/wiki-style-guide.md` (no screenshots on this page, so skip steps 2 to 4 of the page card procedure). Sources:
`docs/scripting-compatibility.md` (the main source), the preludes in `src/Yaapic.Scripting` (the truth: every member listed must exist
there), the U-02 card, ADR 0009, the Runner section of `docs/automation.md`.

Content: one `##` section per object (`yaapic.info`, `yaapic.variables`, `yaapic.environment`, `yaapic.collectionVariables`,
`yaapic.globals`, `yaapic.iterationData`, `yaapic.request`, `yaapic.response`, `yaapic.test`, `yaapic.expect`, `yaapic.sendRequest`,
`yaapic.cookies`, `yaapic.execution` (`setNextRequest`, `skipRequest`), `console`), each with a table `| Member | JavaScript | Lua |
What it does |` and one short example per language; a "Differences from Postman" section condensed from the compatibility doc; the
Lua specifics (1-based arrays, `nil` and JSON null, assertion syntax); the limits. Member names are copied from the preludes, never
invented; anything listed as unsupported in the compatibility doc is listed as unsupported.

## Out of scope

Screenshots; how to open the script editor (page 12).

## Acceptance criteria

- [x] Page written per the style guide; every member checked against the preludes;
- [ ] one JavaScript and one Lua example taken from the
  page run once in the app (`pwsh tools/wiki/Start-WikiApp.ps1`) when the host is Windows, else say in the Notes that they were checked
  against the conformance tests instead.
- [x] `pwsh tools/wiki/Test-WikiLinks.ps1` exits 0.
- [x] 0 warnings, all tests green.

## Suggested commit message

`docs(wiki): add the Script API reference page`

## Notes

- Page: `docs/wiki/Script-API-Reference.md` (no screenshots). Every member was read in the preludes of `src/Yaapic.Scripting` (JavaScript and
  Lua), and the code wins over `docs/scripting-compatibility.md`.
- Not run in the app (`Start-WikiApp.ps1`), so the first acceptance item stays unticked as written. Instead a throw-away workspace
  (outside the repository) was run with `yaapic-cli` built from `src/Yaapic.Cli` against the sample API: about 60 members in each
  language (info, the four variable scopes, request and URL reads and writes, response members, `response.to`, about 70 `expect` calls,
  `sendRequest` in the string, options, `await` and callback forms, cookies, `iterationData` with a CSV, `setNextRequest`,
  `skipRequest`, the unsupported members and the console formats), and every code block of the page ran with no failed test and no
  script error. The `Tests` tab and console rendering of the app were not seen.
- Not run: `yaapic.request.body.urlencoded` writes, `url` setters in JavaScript (`protocol`, `host`, `port`, `path`, `hash`), `skipRequest` in the request editor,
  `setNextRequest` outside a run (warning), `yaapic.test` with `done`, and the Lua `instance_of` stub: written from the preludes only.
- Differences from the docs: `docs/scripting-compatibility.md` says `yaapic.request.auth` is unsupported; reading `yaapic.request.auth` itself does not
  raise in JavaScript, only using a member of it does (the Lua stub raises on `.x`). In a pre-request script `yaapic.request.url` keeps `{{baseUrl}}`, so
  `protocol`, `port` and `host` are empty or the variable name. `yaapic.response.to` keeps its `not` flag on the object, so a stored
  `const to = yaapic.response.to` gets negated for every later call: the page says to write `yaapic.response.to` each time.
- Lua only: `yaapic.json` and `yaapic.null` are documented on the page. `to_json` exists on `iteration_data`.
