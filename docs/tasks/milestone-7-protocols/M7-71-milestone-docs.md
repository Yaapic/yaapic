# M7-71: Milestone 7 docs

Status: todo
Platform: any
Depends on: M7-67, M7-68, M7-69, M7-70, M7-55, M7-56, M7-57, M7-58, M7-59, M7-62, M7-63, M7-64, M7-65, M7-66

## Goal

The documentation matches what milestone 7 delivered, and the task index records the milestone summary.

## Design decisions

- Read first: M6-60 (the same card for milestone 6) and the "Milestone 6 summary" block of `docs/tasks/README.md`, ADRs 0024 to 0027,
  `docs/spikes/m7-protocols.md`, the Notes sections of the M7 cards.
- `docs/architecture.md`: a "Protocols (milestone 7)" section with small diagrams in the existing style: `RequestEditorViewModel` ->
  `ProtocolSessionViewModel` (WebSocket, SSE, Socket.IO, MQTT, gRPC) -> Core sessions (`WebSocketSession`, `SseSession`, `SocketIoSession`,
  `MqttSession`, `GrpcSession`) -> ports (`IWebSocketConnector`, `ISseConnector`, `IMqttConnector`, `IGrpcInvoker`) -> adapters;
  `ProtocolTargetResolver`; `MessageLog`; the gRPC schema pipeline (`ProtoTokenizer`/`ProtoParser`/`ProtoSchemaLoader` or
  `GrpcReflectionClient`/`DescriptorDecoder` -> `ProtoSchema` -> `ProtoJsonEncoder`/`ProtoJsonDecoder`); GraphQL (`GraphQlBody`,
  introspection) and SOAP (`SoapTemplate`, `SoapFaultReader`).
- `docs/file-format.md`: check the M7-07 and M7-11 sections.
- `docs/dependencies.md`: `Grpc.Net.Client`, `MQTTnet`, the embedded well-known `.proto` files (BSD-3-Clause) and the test-only packages.
- New `docs/protocols.md` (user level): one section per protocol (URL forms, options, composer formats, what the log shows, limits,
  authentication, certificates), GraphQL (body, variables, schema explorer), SOAP (template, faults), gRPC (reflection versus `.proto`
  files, import paths, JSON mapping and its `Any` difference, streaming, deadlines, status codes), what protocol requests do not do
  (scripts, Runner, export, history), troubleshooting (handshake refused, `UNIMPLEMENTED` reflection, import not found, broker refusal).
- `README.md` (repository root): the feature list gains the protocols.
- `docs/tasks/README.md`: the "Milestone 7 summary" block after the card table (delivered, deferred, open blocked cards M7-17, M7-73,
  M7-74, runtime checks not run) in the style of the Milestone 6 summary.

## Out of scope

Screenshots (M7-72).

## Acceptance criteria

- [ ] The documents above are updated and their relative links work (open each).
- [ ] No code changed; the build still has 0 warnings.

## Suggested commit message

`docs: document the milestone 7 protocols`
