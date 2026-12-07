# M9-110: Docs and WinUI screenshots: flow fixes and run visuals

Status: todo
Platform: windows
Depends on: M9-104, M9-106, M9-107, M9-109

## Goal

Document the run visuals and the M9-26 fixes, and retake the affected WinUI screenshots so `docs/screenshots/m9/README.md` lists every
defect as fixed (with its commit) instead of open.

## Design decisions

- Read first: M9-25, M9-26 (capture steps and Notes), M9-100 to M9-109 (their Notes); `tools/screenshots/Capture-WinUI.ps1` (`flows`
  seed), `tools/screenshots/Capture-M9.ps1`, `docs/screenshots/m9/README.md`, `docs/wiki/Flows.md`, `docs/wiki-style-guide.md`.
- `docs/wiki/Flows.md`, "Run a flow" (step 1 today says "Each node shows a badge … Links taken during the run are highlighted"):
  describe the node colours (running pulse, passed, failed or error, skipped, not reached dimmed), the edge colours (travelled now,
  taken, taken after a failure, not taken), that badges and screen-reader status carry the same information, that animations follow the
  Windows "Animation effects" setting, and on macOS/Linux the `YAAPIC_REDUCE_MOTION=1` variable. Mention collapsing the results panel
  and that clicking a step row shows its node at 100 %. Same for the French page if the wiki has one.
- Screenshots, light and dark, English, same seed and size (1440 × 900): retake `canvas-*` (backward edge), `results-*`,
  `results-failed-*` (row highlight, node revealed), `inspector-subflow-*` (default text, sections); add `running-*` (a run paused on a
  delay node: pulse frozen mid-way is fine) and `results-collapsed-*`. Add a delay step to the seed only if no node runs long enough to
  capture; keep the existing names so the wiki links stay valid.
- README: replace "Defects found" by "Defects found and fixed": each of the five with the card and commit that fixed it; add the new
  files to the table. Copy the updated light captures to `docs/wiki/images/` (`26-flows-*.png`) as M9-26 did.
- ADR 0031 is already updated by M9-100 and M9-103; check it matches what shipped.

## Out of scope

Avalonia screenshots; video captures of the animation.

## Acceptance criteria

- [ ] Wiki page(s), screenshots, README and wiki images committed; every M9-26 defect marked fixed with its commit.
- [ ] No process left running; 0 warnings, all tests green.

## Suggested commit message

`docs: document flow run visuals and retake the flows screenshots`
