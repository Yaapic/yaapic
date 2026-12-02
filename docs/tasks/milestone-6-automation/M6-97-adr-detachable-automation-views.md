# M6-97: ADR 0029: detachable automation views (Monitors first)

Status: done
Platform: any
Depends on: M6-81

## Goal

Record the product request of 2026-12-02 ("When on the Monitors screen, be able to undock (detach) it into its own window, so it
stays open while I go back to other screens in the main window") as ADR 0029, so M6-98 to M6-100 have one reference.

## Design decisions

- `docs/adr/0029-detachable-automation-views.md`, status `Accepted`, written with this card (see the ADR for the options and the rules):
  Monitors only for now, the mechanism generic over `ShellSection`; one shared `MonitorsViewModel` with a second view in the detached
  window; a detached section is never `Section` (every entry point activates the detached window); no placeholder in the main window;
  "Back to the main window" re-docks and shows Monitors, closing the window re-docks without changing the section; no prompt on re-dock;
  closing Yaapic closes the detached window and asks about unsaved monitor edits over it; dialogs owned by the last activated window;
  nothing persisted across launches; the same on WinUI and Avalonia.
- `docs/adr/README.md`: row 0029 added. ADR 0023: "Amended by ADR 0029" added under "See also"; nothing else changed.

## Out of scope

Code (M6-98 to M6-100), user docs (M6-93).

## Acceptance criteria

- [x] `docs/adr/0029-detachable-automation-views.md` exists with context, options, Native AOT risks, decision and out of scope; the ADR
  index lists it.
- [x] ADR 0023 points at ADR 0029; Markdown links resolve.

## Suggested commit message

`docs(adr): add ADR 0029 for detachable automation views`
