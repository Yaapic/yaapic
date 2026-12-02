# W-01: ADR 0030 and the wiki style guide

Status: done
Platform: any
Depends on: none

## Goal

Fix every decision the wiki cards need: where the pages live, their names and order, how images are named and referenced, the theme,
the tone, the sample data rules and the publication flow, so that no later card makes a design choice.

## Design decisions

- `docs/adr/0030-user-wiki.md`: author in `docs/wiki/` (flat, GitHub wiki names), publish by copy with explicit approval, the 26 pages
  with their `NN` numbers and content, scope rules (v0.5.0 only, WinUI screenshots only), reproducible screenshots (sample workspace,
  sample API on port 5200, English through `preferences.json`, light theme).
- `docs/wiki-style-guide.md`: audience and tone, page skeleton, how to write steps, screenshot rules (`NN-page-topic.png`, light,
  1920 x 1200 px, crops, 300 KB, alt text, no personal data), the page card procedure shared by W-04 to W-21.
- Row 0030 in `docs/adr/README.md`.

## Out of scope

Wiki pages, the sample workspace, scripts.

## Acceptance criteria

- [x] ADR 0030, the style guide and the ADR index row are committed.

## Suggested commit message

`docs: plan the user wiki (ADR 0030, style guide, task cards)`

## Notes

- Written together with the cards W-02 to W-23 (the same way as ADR 0029 with M6-97), hence `done`.
