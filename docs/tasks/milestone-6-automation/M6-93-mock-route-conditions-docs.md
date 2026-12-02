# M6-93: Docs: mock route conditions

Status: todo
Platform: any
Depends on: M6-92, M6-90, M6-91, M6-94, M6-95, M6-96, M6-98, M6-99, M6-100

## Goal

The user and contributor docs describe conditional mock routes (ADR 0028) and no longer say that matching on query, headers or body
is not supported.

## Design decisions

- Read first: ADR 0028, `docs/automation.md` ("Mock servers": "Definition", "Matching", "No match", "Log"; "Not delivered in
  milestone 6"), `docs/architecture.md` (the mock paragraph after the M6 diagram), the "Milestone 6 summary" of `docs/tasks/README.md`,
  the Notes of M6-86 to M6-92 (anything not verified must be stated).
- `docs/automation.md`, "Mock servers":
  - "Definition": the route list gains "conditions" after "delay".
  - "Matching": replace the last sentence "Matching on query, headers or body is not supported." with: "A route can also carry
    **conditions**; it matches only when every enabled condition is met, and the first such route in list order wins, so put a route with
    conditions before a fallback route without any. See *Conditions*."
  - New paragraph **Conditions.** after "Matching": the four sources (query parameter, header, body, path parameter) and what each
    compares; the seven operators with their editor labels; header names ignore case, everything else is case-sensitive (use `(?i)` in a
    regex); repeated query keys or headers: any value can match, and "does not equal" / "does not contain" are met when the value is
    absent; body: an empty name is the whole body as text (any content type), a JSON path (`user.id`, `$.items[0].sku`, `['odd.key']`)
    reads the JSON body, numbers compare as text (`1.0` is not `1`), a body that is not JSON matches no path; regex: .NET syntax,
    unanchored, 100 ms limit per value (a slower pattern does not match), an invalid pattern is refused at Save with the parser's message.
    Then the bearer example as a two-row table (route, condition, status): `GET /me` + `Authorization equals Bearer test-token` -> 200,
    `GET /me` without condition -> 403, with a reminder to use a fake token (no secrets in mock files).
  - New paragraph **Choosing a route from the client.** `x-mock-response-name` and `x-mock-response-code` as in ADR 0028 (Postman
    compatible, conditions skipped, fallback to normal matching).
  - "No match": add "When some routes matched the method and path but not their conditions, the body also lists them:
    `{"error":"No mock route matches GET /me","unmetConditions":["Current user"]}`."
  - "Not delivered in milestone 6": remove "mock matching on query, headers or body, ".
  - "Editing" (unsaved edits, M6-94 to M6-96, added 2026-12-02): after "Changes are applied with Save." add "Save and Revert stay
    at the bottom of the editor and are enabled only while there are unsaved edits; a dot marks the server and each new or changed
    route, and "Unsaved changes" shows next to Save. A running server keeps answering with the saved routes until you save.
    Selecting another server or closing Yaapic with unsaved edits asks first."
- Detached Monitors window (ADR 0029, M6-97 to M6-100, added 2026-12-02), `docs/automation.md`:
  - In the intro on the views in the main window, add: "The Monitors view can also be detached into its own window with **Open in a
    separate window** (top right of the view): the main window goes back to the requests and the Monitors window stays open beside it.
    While it is detached, the rail entry, the palette, the folder menu and the status bar item bring that window to the front. **Back to
    the main window**, or closing that window, docks it again. Closing Yaapic closes it too. Yaapic always starts with Monitors docked."
    Link ADR 0029 next to ADR 0023.
  - "Monitors": add "Monitors keep running while the view is detached." and, under unsaved edits or at the end of the section,
    "Closing Yaapic with unsaved monitor edits asks first."
- `docs/architecture.md`: in the M6 paragraph that describes `ShellViewModel.Section`, add one sentence: "A detachable section (only
  `Monitors`, ADR 0029) can be moved to a secondary window: `ShellViewModel.Detach`/`Redock` keep the detached set, a detached section is
  never `Section`, and `DetachedWindowRequested`/`Redocked` tell the front-end to open, activate or close its `DetachedViewWindow`, which
  hosts a second view bound to the same view model."
- `docs/tasks/README.md`, Milestone 6 summary, "Delivered": after the ADR 0023 mention add "the Monitors view can be detached into its own
  window (ADR 0029, M6-97 to M6-100)"; add ADR [0029](../adr/0029-detachable-automation-views.md) to the documentation list.
- `docs/architecture.md`: in the mock paragraph, mention that `MockRouteMatcher.Select` evaluates `MockConditionEvaluator` over a
  lazily parsed `MockRequestBody` (one sentence); no diagram change.
- `docs/tasks/README.md`, Milestone 6 summary: in "Deferred" remove "mock matching on query, headers or body, "; in "Delivered", after
  the mock servers sentence add "route conditions on query, headers, body and path parameters (ADR 0028, M6-84 to M6-93)"; add ADR
  [0028](../adr/0028-mock-route-conditions.md) to the documentation list; add the end-to-end class `MockConditionsEndToEndTests`.
- Screenshots: none required; if `docs/screenshots/m6/` has a Mock servers capture, leave it (a refresh is a separate visual card).

## Out of scope

ADR text (M6-84), code.

## Acceptance criteria

- [ ] `rtk grep -n -i "not supported\|query, headers or body" docs/automation.md docs/tasks/README.md` finds no statement that mock
  matching on query, headers or body is missing.
- [ ] The conditions paragraph covers every rule listed above; Markdown links resolve.
- [ ] `docs/automation.md` and `docs/architecture.md` describe the detached Monitors window as above, matching the Notes of M6-99 and
  M6-100 (anything not verified there is not claimed).

## Suggested commit message

`docs: describe mock route conditions`
