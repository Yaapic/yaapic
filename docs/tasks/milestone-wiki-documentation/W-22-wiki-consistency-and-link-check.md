# W-22: Wiki consistency and link check

Status: todo
Platform: any
Depends on: W-21

## Goal

Read the whole wiki once as a user would and make it consistent: terms, UI labels, cross-links, screenshots, scope.

## Design decisions

- Run `pwsh tools/wiki/Test-WikiLinks.ps1 -Strict`: 0 errors, 0 pending.
- External links: fetch each `http(s)` link the checker lists (`Invoke-WebRequest -Method Head`, GitHub may need GET); fix or remove dead
  ones.
- Terms: one name per concept across pages, matching the English UI (for example "Mock servers", "Runner", "Load test", "environment",
  "collection", "folder", "secret vault"); build the list from `strings.en.json` and fix the pages, not the app.
- UI labels: every bold label exists in `src/Yaapic.Localization/strings.en.json` (write a throw-away script that extracts `**...**` and
  searches the file; list in the Notes the ones that are not strings, such as keys).
- Scope: search the pages for features of blocked or `todo` cards (ADR 0030, "Scope rules") and remove any claim; check every "Platform
  notes" section against `RELEASE_NOTES.md` and the current task statuses (an Avalonia card may have become `done` since: if so, the
  note is updated, not the screenshots).
- Screenshots: every PNG named by the rule, at most 300 KB, referenced once, alt text meaningful; open each and check again for personal
  data. If a screenshot is out of date with the page, recapture it with `Capture-Wiki.ps1` (Windows host); on another host, list it in
  the Notes for a Windows follow-up.
- "See also" sections: each page links to 2 to 5 related pages and is linked from at least one other page besides the sidebar.
- `_Footer.md` names the version the pages describe; if a release newer than 0.5.0 exists by then, do not bump it: list the gap in the
  Notes for the product owner.

## Out of scope

Publishing (W-23), new pages.

## Acceptance criteria

- [ ] `Test-WikiLinks.ps1 -Strict` exits 0; external links checked.
- [ ] Terms and labels consistent; no out-of-scope feature described; platform notes current.
- [ ] Notes list what was changed and anything left for a Windows host.
- [ ] 0 warnings, all tests green.

## Suggested commit message

`docs(wiki): consistency and link pass`

## Notes
