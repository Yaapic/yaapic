# M9-27: Flows polish from the WinUI smoke test

Status: done
Platform: any
Depends on: M9-21

## Goal

Fix the four issues found during the WinUI smoke test of M9-21: plural forms in the run summary, "New flow" saving before the
unsaved-edits prompt, added nodes overlapping, and nodes left outside the visible canvas when the results panel opens.

## Design decisions

- Read first: M9-15, M9-17, M9-18, M9-21 (Notes); `src/Yaapic.ViewModels/Flows/FlowsViewModel.cs` (`NewFlowAsync`, `DuplicateAsync`,
  `ConfirmLeaveAsync`), `FlowsViewModel.Run.cs` (`SummaryText`), `FlowCanvasViewModel.cs` (`AddNode`, `SetViewportSize`, `Fit`),
  `src/Yaapic.Core/Flows/Canvas/FlowGeometry.cs`, `src/Yaapic.Localization/strings.*.json` (`flows.summary`).
- **Summary plurals** ("1 requests", "1 steps"): `flows.summary` becomes a join of parts with one/other strings:
  `flows.summary.steps.one` "{0} step"/"{0} étape", `.other` "{0} steps"/"{0} étapes"; `flows.summary.requests.one` "{0} request"/"{0}
  requête", `.other` "{0} requests"/"{0} requêtes"; `flows.summary.passed.one` "{0} test passed"/"{0} test réussi", `.other` "{0} tests
  passed"/"{0} tests réussis"; `flows.summary.failed` "{0} failed"/"{0} en échec" (invariable). A `FlowTexts.Count(int n, string one,
  string other)` helper picks `one` for n == 1 in English and for n of 0 or 1 in French (the current UI culture of the localizer);
  parts joined with " · ", duration last. Remove the old `flows.summary` key.
- **New flow ordering**: `NewFlowCommand` and `DuplicateCommand` call `ConfirmLeaveAsync` first; Cancel creates and saves nothing;
  Save saves the current flow before the new one is created (Duplicate then copies the just-saved definition); Discard reverts.
- **Overlapping nodes**: `AddNode` starts at the snapped viewport centre and moves down one grid step at a time while the new node's
  rectangle (`FlowGeometry` size of its kind), grown by one grid step on each side, intersects any existing node; at most 100 steps,
  then it keeps the last place. ADR 0031 "Editor interaction" ("moved by one grid step while the place is taken") is updated to say
  this.
- **Nodes outside the view when the results panel opens**: `SetViewportSize` with a new size after the first fit keeps the canvas point
  at the old viewport centre at the new centre (offset moved by half the size change); then, if every node was fully visible before the
  change and is not after it, it calls `Fit`. No view change is needed (the WinUI canvas already forwards `SizeChanged`).

## Out of scope

The CLI summary line (English plain text, unchanged); Avalonia (gets the fixes through the shared view models).

## Acceptance criteria

- [x] Tests in `Yaapic.ViewModels.Tests/Flows/`: summary text for 0, 1 and 2 steps/requests/tests in English and French; New and
  Duplicate with unsaved edits ask first, and Cancel leaves the store and the list unchanged; adding three nodes in a row gives three
  non-overlapping rectangles; a height reduction keeps the centre point, and refits when it would hide a node that was visible.
- [x] Manual check on the WinUI published exe (PASS / not run in Notes): the four issues no longer reproduce. Not run (covered by view model tests).
- [x] Localization tests green; architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`fix(flows): plural summary, new-flow prompt, node placement and viewport on resize`
