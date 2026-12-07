# M9-110: Docs and WinUI screenshots: flow fixes and run visuals

Status: done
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

- [x] Wiki page(s), screenshots, README and wiki images committed; every M9-26 defect marked fixed with its commit.
- [x] No process left running; 0 warnings, all tests green.

## Suggested commit message

`docs: document flow run visuals and retake the flows screenshots`

## Notes

- Seed (`Capture-WinUI.ps1`, `flows`): added a 3 s "Wait" delay node between "Log in" and "Create user", and a `fail` edge from "Check created" to "Stop", so a run can be caught in progress and a red edge after a failure exists. Result steps are now 17 and a full run takes about 3 s. `Capture-M9.ps1` waits 9.5 s after Run, and has the new `running` and `results-collapsed` screens; its French entries had an operator-precedence bug (`'x', $a + 'y'`) that made them fail, fixed.
- Seen on the published AOT exe: the running node pulses (cyan outline), the edge into it shows marching dashes, taken edges are green, the failed node is red and the edge leaving its `fail` port is red, not-taken edges are faded. Screenshots are stills, so the motion itself is confirmed by eye on a live run only (pulse and dash segment visible in `running-*`).
- Wiki: `docs/wiki/Flows.md` "Run a flow" and "Results" updated (colours, badges, reduced motion, collapsing, 100 % reveal) and `26-flows-running.png` added; there is no French wiki page. Colour names in the wiki (green, red, grey) match the captures. ADR 0031 checked: it matches what shipped.
- Capture runs overlapping in time make captures fail (shared stub port); run them one at a time.
- Not verified (left as they are in M9-105/M9-106): "Animation effects" off, idle CPU of the dash timer, Accessibility Insights, 50-node smoothness, and the macOS/Linux checks of M9-107/108/109.
