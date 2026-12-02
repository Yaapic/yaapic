# M6-92: End-to-end tests: mock route conditions

Status: todo
Platform: any
Depends on: M6-86, M6-88, M6-89

## Goal

Drive conditional mock routes through the real shell, the real file store and real loopback sockets.

## Design decisions

- Read first: ADR 0028, M6-58 and `tests/Yaapic.Infrastructure.Tests/EndToEnd/Milestone6MocksAndLoadEndToEndTests.cs` (fixture,
  free-port helper, sending from Yaapic requests), M6-89 (editing conditions through `shell.Mocks`).
- New class `tests/Yaapic.Infrastructure.Tests/EndToEnd/MockConditionsEndToEndTests.cs`, same fixture. Create one server through
  `shell.Mocks` on a free port, conditions added through the view model (`AddConditionCommand` and the row properties), routes in this
  order:
  1. `GET /me` 200 body `{"user":"ok"}`, condition `header authorization equals Bearer test-token` (lower-case name on purpose);
  2. `GET /me` 403 body `{"error":"forbidden"}`, no condition;
  3. `GET /search` 200 body `{"page":2}`, condition `query page equals 2`;
  4. `GET /search` 200 body `{"page":1}`, condition `query page missing`;
  5. `POST /orders` 201, conditions `body customer.id regex ^c-\d+$` and `body items[0].sku exists`;
  6. `POST /orders` 400, condition `body $ exists` (any valid JSON);
  7. `POST /orders` 415, no condition (non-JSON bodies);
  8. `GET /users/:id` 200, condition `param id regex ^\d+$`, then `GET /users/:id` 404 body `{"error":"bad id"}` named "Bad id".
- Send **from Yaapic requests** (request editor, real transport) and assert: `/me` with `Authorization: Bearer test-token` -> 200,
  wrong token -> 403, no header -> 403; `/search?page=2` -> page 2, `/search` -> page 1, `/search?page=3` -> 404 whose body lists
  `unmetConditions` for both `/search` routes; `/search?page=1&page=2` -> page 2 (repeated keys); orders with a valid JSON body -> 201,
  JSON missing `items` -> 400, `text/plain` body `hello` -> 415; `/users/42` -> 200, `/users/abc` -> "Bad id" 404;
  `x-mock-response-name: Bad id` on `/users/42` -> the "Bad id" route; `x-mock-response-code: 403` on `/me` with the right token -> 403.
  The log lists each request with the matched route name, or "no match" for the unmet case.
- Persistence: after Save, the `mocks/*.mock.yaml` file contains the `conditions` blocks (assert on a few lines), and a fresh
  `FileMockServerStore` loads a definition equivalent (`IsEquivalentTo`) to the saved one. Editing a condition and saving changes the
  next answer while the server runs. Saving a route with regex `(` returns the validation error and the running server keeps answering
  with the previous definition.
- Keep the class under 20 s of wall time; stop the server at the end (no port left open).

## Out of scope

UI tests, load tests.

## Acceptance criteria

- [ ] The test class passes locally and in the CI configuration (loopback only, no external network); no port left open afterwards.
- [ ] Architecture tests green, 0 warnings, all tests green.

## Suggested commit message

`test: add end-to-end tests for mock route conditions`
