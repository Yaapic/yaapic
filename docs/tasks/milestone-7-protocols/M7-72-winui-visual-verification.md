# M7-72: WinUI visual verification of the milestone 7 views

Status: todo
Platform: windows
Depends on: M7-55, M7-56, M7-57, M7-58, M7-59

## Goal

Screenshots of the new WinUI views on the Native AOT build, compared with the existing design, with the defects found fixed or listed.

## Design decisions

- Read first: M6-61 and M6-83 (the same card for milestone 6: screenshot tooling, folder layout, README of findings),
  `design/mockups/README.md` (no mockup exists for the protocol views: compare with the request editor and response panel mockups for
  spacing, typography and colours).
- `docs/screenshots/m7/`: light and dark, English: the new-request menu and tab drop-down; a WebSocket tab connected with a few messages and a
  JSON detail; an SSE tab; a Socket.IO tab with the settings; an MQTT tab (Publish, Subscriptions, Connection); a gRPC tab loaded by
  reflection with a unary response and a streaming log; the GraphQL body with the schema explorer; a SOAP fault banner. French: one
  screenshot of the WebSocket and gRPC tabs. Local servers only (started for the check and stopped after).
- `docs/screenshots/m7/README.md`: what was captured, the defects found, fixed (with the commit) or left open.

## Out of scope

Avalonia screenshots (the Avalonia cards carry their own runtime checks).

## Acceptance criteria

- [ ] Screenshots and README committed; every defect fixed or listed.
- [ ] No process left running; 0 warnings, all tests green.

## Suggested commit message

`docs: add the milestone 7 WinUI screenshots`
