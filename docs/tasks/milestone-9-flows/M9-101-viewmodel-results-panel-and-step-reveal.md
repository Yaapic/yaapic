# M9-101: ViewModel: collapsible results, refit on resize and step reveal

Status: done
Platform: any
Depends on: M9-27

## Goal

The view-model half of defects 2 and 3 of M9-26 (`docs/screenshots/m9/README.md`): the results panel can be collapsed so the canvas
gets its height back (and a fitted flow refits to the larger area), and clicking a step row brings its node into view at a readable
zoom instead of only selecting it at 30 %.

## Design decisions

- Read first: M9-18, M9-27 (viewport on resize); `src/Yaapic.ViewModels/Flows/FlowsViewModel.Run.cs` (`OnSelectedStepChanged`,
  `ClearResults`), `FlowCanvasViewModel.cs` (`Select`, `Fit`, `SetViewportSize`, `SetViewport`), `src/Yaapic.Core/Flows/Canvas/FlowViewport.cs`.
- **Collapse**: `FlowsViewModel.IsResultsExpanded` (`[ObservableProperty]`, default `true`, kept for the session, not reset by a new
  run or by `ClearResults`) and `ToggleResultsCommand` (flips it). The views (M9-104, M9-107) keep the status and summary line visible
  and hide the filter, export, step list and details when collapsed. New strings `flows.results.hide` "Hide results" / "Masquer les
  résultats" and `flows.results.show` "Show results" / "Afficher les résultats"; `ToggleResultsText` returns the one that applies (the
  button's accessible name and tooltip).
- **Refit while fitted**: a private `_fitted` flag, set by `Fit` (and the pending first fit), cleared by every user viewport change
  (pan, wheel, zoom buttons, `ResetZoom`, `Reveal`). `SetViewportSize` with a new size calls `Fit` when `_fitted` is set; otherwise it
  keeps M9-27's behaviour (keep the centre, refit only when a visible flow would be hidden). Collapsing the panel after Fit therefore
  grows the zoom; a user who zoomed in keeps their view.
- **Reveal**: new `FlowCanvasViewModel.Reveal(Guid nodeId)`: selects the node like `Select`; then when `Zoom < RevealZoom` (new public
  const `0.75`) it sets the zoom to `1` and centres the node; otherwise it pans only when the node is not fully visible (today's
  `Select` behaviour). `OnSelectedStepChanged` calls `Reveal` instead of `Select` (still on the top-level ancestor of nested rows).
  Issue clicks (`FlowIssuesViewModel`) keep `Select`.
- Raising `SelectionChanged` again for an already-selected node is not needed: `Reveal` moves the viewport even when the selection is
  unchanged (clicking the same row twice re-centres it).

## Out of scope

The view changes (M9-104 WinUI, M9-107 Avalonia): panel layout, default panel height, the selected-row highlight and the zoom-independent
selection outline.

## Acceptance criteria

- [x] `tests/Yaapic.ViewModels.Tests/Flows/FlowCanvasViewModelTests.cs`: `Reveal` at zoom 0.3 gives zoom 1 with the node centre at the
  viewport centre; at zoom 1 with the node visible the viewport does not move; at zoom 1 with the node off screen it pans without zooming;
  after `Fit`, a taller viewport refits (zoom grows); after a pan, a taller viewport keeps the centre and the zoom (M9-27 tests green).
- [x] `FlowsViewModelRunTests.cs`: selecting a nested step reveals its top-level flow node; `IsResultsExpanded` survives a second run;
  `ToggleResultsCommand` flips it and `ToggleResultsText` follows, in English and French.
- [x] Localization tests green (both JSON files have the new keys); 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(flows): collapsible results, refit while fitted and reveal the clicked step`
