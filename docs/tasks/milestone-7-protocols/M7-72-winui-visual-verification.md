# M7-72: WinUI visual verification of the milestone 7 views

Status: done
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

- [x] Screenshots and README committed; every defect fixed or listed.
- [x] No process left running; 0 warnings, all tests green.

## Suggested commit message

`docs: add the milestone 7 WinUI screenshots`

## Notes

- 26 PNGs under `docs/screenshots/m7/` (24 English dark and light, 2 French), captured by `tools/screenshots/Capture-M7.ps1` against `tools/screenshots/ProtocolServers` (loopback HTTP, WebSocket, SSE, Socket.IO, MQTT and gRPC servers started for the check and stopped after). The app was driven through UI Automation.
- Real defect found and fixed: every protocol tab opened as the HTTP editor under Native AOT (`ItemsSource` with `IReadOnlyList` threw inside a dependency property callback). Also fixed: clipped Clear button, class-name row names. Open defects O1 to O9 and everything not driven are listed in `docs/screenshots/m7/README.md`; the runtime boxes of M7-53, M7-57, M7-58 and M7-59 stay unticked.
