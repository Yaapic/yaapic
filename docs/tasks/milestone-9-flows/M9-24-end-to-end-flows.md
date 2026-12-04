# M9-24: End-to-end tests: flows

Status: todo
Platform: any
Depends on: M9-14, M9-19, M9-96, M9-98

## Goal

Run flows through the real shell, script engines, stores and loopback server, and through `yaapic-cli`: branching, loops, variables,
scripts, persistence and reports.

## Design decisions

- Read first: M6-57 (the Runner end-to-end tests); `tests/Yaapic.Infrastructure.Tests/EndToEnd/` (`ScriptedShellFixture`,
  `LoopbackServer` with echo, `/status/{code}`, `/delay/{ms}`, `TempWorkspace`), the CLI end-to-end tests of M6-72.
- `tests/Yaapic.Infrastructure.Tests/EndToEnd/Milestone9FlowsEndToEndTests.cs`. Requests and flows are written through the stores; the
  flow runs through `shell.Flows` (`SelectAsync`, `RunCommand`). Scenarios (assert steps, console, stores and files):
  1. start -> login request (a POST whose JSON body holds `"token": "abc"`, returned by the echo) -> `setVariable token` from the body
     path of that token in the echo format -> request sending `Authorization: Bearer {{token}}` -> assert on the echoed header
     (`equals Bearer abc`) -> end;
  2. condition on `/status/500` routes to the `false` branch, `/status/200` to `true`;
  3. `forEach` over a 3-item array from the echo body calls a request per item with `{{item}}` in the URL, then `done` once;
  4. a JavaScript script node and a Lua script node set a local variable used by the next request, and write a test;
  5. a request script sets an environment variable; with "keep variable values" on, the environment file on disk has it; off, it does
     not but the next request still sees it;
  6. a request error (unreachable port) routed to `error`, and unrouted (run `Failed`);
  7. a retry loop (condition back to the request) stops at the step guard; Stop during `/delay/2000`;
  8. the JSON and JUnit exports through `FakeDialogService.SavedFiles` parse and contain no secret value;
  9. flow sends do not reach the history store;
  10. `yaapic-cli flow` on the same workspace: exit 0 for scenario 1, exit 1 for a failing assert, the workspace unchanged;
  11. sub-flows (ADR 0037): scenario 1's login chain saved as a "Login" flow with input `user` and output `token`, called from another
      flow through a `flow` node that maps `user` and renames `token`; the caller's next request sends the token; the results have
      the nested steps with `ParentIndex`; the JSON export has `parent` and `subFlow`; the same flow through `yaapic-cli flow` exits 0;
      after deleting "Login", the caller has a `flowNotFound` issue and `yaapic-cli flow` exits 3.
- Tests that need the native engines follow the skip rules of the milestone 3 end-to-end tests.

## Out of scope

UI tests.

## Acceptance criteria

- [ ] The test class with the scenarios above passes locally and in the CI configuration (no external network).
- [ ] Architecture tests green, 0 warnings, all tests green.

## Suggested commit message

`test: add end-to-end tests for flows`
