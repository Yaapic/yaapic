# M7-73: Scripts, tests and the Runner for protocol requests

Status: blocked
Platform: any
Depends on: M7-52

## Goal

Decide whether WebSocket, SSE, Socket.IO, MQTT and gRPC requests take part in scripts, tests, the Runner, monitors and `yaapic-cli`.

## Open question (product decision, answer before picking this card)

M7 (ADR 0024) keeps scripts on protocol requests in the file but never runs them, and the Runner skips these requests. Postman offers no
scripts for WebSocket or MQTT and limited ones for gRPC (`pm.response.messages`, `pm.response.statusCode`). What should Yaapic do?

1. **gRPC unary and client-streaming calls only**: pre-request and post-response scripts run as for HTTP; `yaapic.response` gains the gRPC
   status (`code`, `name`), the response JSON (`json()`), headers and trailers; tests work; the Runner, monitors and the CLI run these calls.
   Streaming and session protocols stay skipped. About 7 cards (host API, JavaScript, Lua, converter and completion, runner step,
   view models, end-to-end).
2. **Option 1 plus a message API for every protocol**: scripts run on connect, on each received message (`yaapic.message`, with a
   per-message test), and on disconnect; the Runner connects, waits a configured time or message count, then disconnects. A larger design
   (an event loop per session, limits, report format); about 15 cards and its own ADR.
3. **Nothing in M7**: protocol requests stay manual tools; revisit after user feedback.

Until answered, no other card depends on this one.

## Acceptance criteria

- [ ] Rewritten after the answer; nothing to implement as is.

## Suggested commit message

`docs: record the decision on scripts for protocol requests`
