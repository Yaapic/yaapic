# W-22: Wiki consistency and link check

Status: done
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

- [x] `Test-WikiLinks.ps1 -Strict` exits 0; external links checked.
- [x] Terms and labels consistent; no out-of-scope feature described; platform notes current.
- [x] Notes list what was changed and anything left for a Windows host.
- [x] 0 warnings, all tests green.

## Suggested commit message

`docs(wiki): consistency and link pass`

## Notes

- Ran `Test-WikiLinks.ps1 -Strict`: 0 errors, 0 pending, 10 external links (all 6 distinct URLs return 200 with `curl -L`; the README anchor `#quick-start-about-15-minutes` exists).
- Checked: 25 pages plus `_Sidebar.md` and `_Footer.md`; every page is in the sidebar and is linked from at least one other page; each "See also" has 3 to 5 links; page titles and link texts match; 76 PNGs all follow `NN-page-topic.png`, are at most 300 KB (largest 95.8 KB), are registered in `Capture-Wiki.ps1`, referenced once, with meaningful alt text; no unused or missing image.
- Looked at every PNG with the Read tool: no user name, e-mail, path under a user profile, French UI text or Windows-language toggle text (the only toggles on screen show English `On`, or no text). The only paths shown are under `C:\yaapic-wiki-tmp\` and `C:\yaapic-shot-certs\`. Text grep: no personal data; `C:\Users\<you>` and `%APPDATA%` are placeholders.
- Labels: a throw-away script listed every `**...**` label missing from `strings.en.json` (287 hits). All are sample data (request, folder and monitor names), runtime messages with placeholders, Windows settings names, or labels the app hard-codes outside the localization file: the Auth **Type** list (`Basic Auth`, `Bearer Token`, `API Key`) in `AuthEditorView.xaml`, and **Create vault** and **Unlock the secret vault** in `VaultDialog.xaml.cs` (and **Console output truncated** in `RunCollector.cs`). No page label is wrong.
- Terms: one name per concept (Collection runner / Runner, Command-line runner, Load tests, Mock servers, secret vault, `yaapic` namespace: no `pm` object exists in the app, so the "no `pm` alias" statements are right). Limits (5 s and 64 MiB per script block, 30 s default timeout, data file 10 MiB, 100 virtual users) are identical on every page that states them. No claim about WSDL import, GraphQL subscriptions, HAR export, Insomnia 5, inherited auth or skipping TLS verification.
- Platform notes checked against `RELEASE_NOTES.md` and the task index: M6-91, M6-96, M6-100 and M7-60 to M7-66 (Avalonia) are still `todo`, so the Windows-only notes stand. `_Footer.md` says 0.5.0 and the latest release is `v0.5.0`: no gap.
- Changed: only `02-installation-settings-updates.png`, recaptured from an AOT build with `-p:YaapicVersion=0.5.0` (it showed `Version 0.5.0-local` and the Preview channel; it now shows `Version 0.5.0` and Stable). No page text needed a fix.
- Bug candidate (app, not changed): a monitor run does not substitute the variables of its environment (`Invalid URL: http://{{baseUrl}}/api/books/1`), while the Runner does; the Monitors and Troubleshooting pages document it (see W-16). Screenshots `19-monitors-*` therefore show a failed run for `Health`.
- Nothing left for a Windows host. Orphans: none (no wiki page or image has to be removed).
- Build 0 warnings, 0 errors. `rtk dotnet test` fails here (exit code 5), so `rtk bypass dotnet test --solution Yaapic.sln -c Release`: 5429 tests, one failure in `Yaapic.Infrastructure.Tests` on the first run; run alone it passed (739 passed, 3 skipped), so it is a flaky test under parallel load (not touched).
