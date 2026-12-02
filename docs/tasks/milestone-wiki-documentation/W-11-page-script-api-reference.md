# W-11: Wiki page Script API reference

Status: todo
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

- [ ] Page written per the style guide; every member checked against the preludes; one JavaScript and one Lua example taken from the
  page run once in the app (`pwsh tools/wiki/Start-WikiApp.ps1`) when the host is Windows, else say in the Notes that they were checked
  against the conformance tests instead.
- [ ] `pwsh tools/wiki/Test-WikiLinks.ps1` exits 0.
- [ ] 0 warnings, all tests green.

## Suggested commit message

`docs(wiki): add the Script API reference page`

## Notes
