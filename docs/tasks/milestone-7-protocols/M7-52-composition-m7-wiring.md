# M7-52: Composition: wire the M7 services

Status: done
Platform: any
Depends on: M7-19, M7-22, M7-26, M7-39, M7-40, M7-43, M7-45, M7-46, M7-48, M7-49, M7-51

## Goal

`AppComposition.CreateShell` builds the protocol services so every front-end gets protocol requests, GraphQL and SOAP with no
further wiring.

## Design decisions

- Read first: `src/Yaapic.Composition/AppComposition.cs` (how the M4 and M6 services are built once, shared, and disposed with the shell),
  `HeadlessComposition.cs` (`yaapic-cli`: nothing to add, protocol requests are skipped by M7-10), M7-42 (`ProtocolServices`,
  `ProtocolSessionFactory`).
- In `CreateShell`: one `ClientWebSocketConnector`, `HttpClientSseConnector`, `MqttNetConnector` and `GrpcNetInvoker` (each with the shared
  `IClientCertificateProvider`), one `FileProtoSourceReader(workspaceRoot)`, the shared `IRequestAuthenticator`, `TimeProvider.System`;
  `ProtocolServices` and `ProtocolSessionFactory` passed to `TabsViewModel` (and through it to every `RequestEditorViewModel`).
- Closing the shell disposes the session of every open tab (connections closed without a prompt, ADR 0024) before the other services
  are disposed; the "Runner or load test in progress" prompt is unchanged.
- `Yaapic.TestDoubles`: a `ProtocolServices` builder over the fakes (`FakeWebSocketConnector`, `FakeSseConnector`, `FakeMqttConnector`,
  `FakeGrpcInvoker`, `InMemoryProtoSourceReader`) for view model tests that build a shell.

## Out of scope

Views.

## Acceptance criteria

- [x] A composition test builds the shell on a temporary workspace and checks: a new WebSocket tab has a `WebSocketSessionViewModel`; a new
  gRPC tab a `GrpcSessionViewModel`; closing the shell disposes an open session (fake connector sees the close); `HeadlessComposition`
  unchanged.
- [x] AOT publish of `Yaapic.App.WinUI` and `Yaapic.App.Avalonia` (host RID): 0 IL2xxx/IL3xxx warnings; both exes start.
- [x] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(composition): wire the protocol services`
