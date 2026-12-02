# M7-74: GraphQL subscriptions

Status: blocked
Platform: any
Depends on: M7-47

## Goal

Decide whether GraphQL subscriptions get first-class support.

## Open question (product decision, answer before picking this card)

ADR 0025 sends GraphQL queries and mutations over HTTP. Subscriptions need a streaming transport. Today a user can already open a WebSocket
request with the subprotocol `graphql-transport-ws` and type the protocol messages (`connection_init`, `subscribe`) by hand. What should
Yaapic do?

1. **`graphql-transport-ws` in the GraphQL body editor**: when the operation is a `subscription`, Send opens a WebSocket (URL `ws(s)` of the
   request), runs `connection_init` (with a JSON payload field), sends `subscribe` with the query and variables, and shows each `next`
   payload in the message log until `complete` or Disconnect. Only the current protocol (`graphql-transport-ws`), not the legacy
   `subscriptions-transport-ws`. About 4 cards (Core protocol over the WebSocket port, view model, WinUI, Avalonia).
2. **Option 1 plus Server-Sent Events** (the `graphql-sse` protocol, distinct connections mode). About 6 cards.
3. **Nothing more**: document the manual WebSocket way in `docs/protocols.md`.

Until answered, no other card depends on this one.

## Acceptance criteria

- [ ] Rewritten after the answer; nothing to implement as is.

## Suggested commit message

`docs: record the decision on GraphQL subscriptions`
