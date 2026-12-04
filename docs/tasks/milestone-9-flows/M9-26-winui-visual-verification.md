# M9-26: WinUI visual verification of the Flows view

Status: todo
Platform: windows
Depends on: M9-21, M9-24, M9-25

## Goal

Screenshots of the Flows view on the Native AOT build, compared with the existing design, with the defects found fixed or listed, and
the wiki screenshots of M9-25 filled in.

## Design decisions

- Read first: M6-83 and M7-72 (screenshot tooling, folder layout, README of findings), `tools/screenshots/`, `design/mockups/README.md`
  (no mockup exists for flows: compare with the Runner and Mock servers views for spacing, typography and colours),
  `docs/wiki-style-guide.md`.
- A seed workspace for the capture (in the screenshot tooling, like the m6 seed): a "Checkout" flow with start, two requests, a
  condition, a for-each, a set-variable, an assert and an end, against the local loopback server.
- `docs/screenshots/m9/`: light and dark, English: the empty section; the canvas with the seed flow (Fit); a node selected with the
  inspector of each of request, condition, for-each and script; a connection being drawn; a finished run with badges, taken edges, the
  results panel and a selected failed step; the issues list with an error. French: the canvas and the results.
- `docs/screenshots/m9/README.md`: what was captured, the defects found, fixed (with the commit) or left open. Copy the wiki images to
  `docs/wiki/images/` as M9-25's placeholders name them.

## Out of scope

Avalonia screenshots (the Avalonia cards carry their own runtime checks).

## Acceptance criteria

- [ ] Screenshots, README and wiki images committed; every defect fixed or listed.
- [ ] No process left running; 0 warnings, all tests green.

## Suggested commit message

`docs: add the milestone 9 flows screenshots`
