# M7-42: ViewModel: request editor protocol switch

Status: todo
Platform: any
Depends on: M7-07, M7-08, M7-10, M7-18, M7-21, M7-25, M7-31, M7-37, M7-41

## Goal

`RequestEditorViewModel` edits protocol requests: protocol picker, protocol session child view model, visible tabs, save and dirty
tracking (ADR 0024, "Editor", "Live sessions").

## Design decisions

- Read first: ADR 0024; `src/Yaapic.ViewModels/Requests/RequestEditorViewModel.cs` (constructor, `ToDefinition`, load, `IsDirty`, send and
  code generation commands), `ScriptSendServices.cs` and `CodeGenerationServices.cs` (optional service records), `Tabs/TabsViewModel.cs`
  (where editors are created and closed), M7-08 (`ProtocolTargetResolver`), M7-41.
- `src/Yaapic.ViewModels/Protocols/`:
  - `ProtocolServices` record: `IWebSocketConnector WebSockets`, `ISseConnector Sse`, `IMqttConnector Mqtt`, `IGrpcInvoker Grpc`,
    `IProtoSourceReader Protos`, `IRequestAuthenticator Authenticator`, `TimeProvider Time`, `string WorkspaceRoot`.
  - `ProtocolSessionViewModel` (abstract, `ObservableObject`, `IAsyncDisposable`): `RequestProtocol Protocol`, `MessageLogViewModel Log`,
    `bool IsActive` (connected or calling; observable), `string StateText`, abstract `HttpRequestDefinition ApplyTo(HttpRequestDefinition d)`
    (writes its options), abstract `void Load(HttpRequestDefinition d)`, abstract `IAsyncRelayCommand PrimaryCommand` and `string PrimaryText`
    (Connect/Disconnect, Invoke/Cancel), event `Changed` (an option edited, for dirty tracking).
  - `IProtocolSessionFactory`: `ProtocolSessionViewModel? Create(RequestProtocol protocol, RequestEditorViewModel editor)`.
    `ProtocolSessionFactory(ProtocolServices services, IDialogService dialogs)` implements it with a `switch` returning null for every
    protocol for now (M7-47 to M7-51 add their case).
- `RequestEditorViewModel`:
  - Optional constructor argument `IProtocolSessionFactory? protocols` (passed down from `TabsViewModel` the same way as the script
    services). `static IReadOnlyList<RequestProtocol> Protocols` (HTTP, WebSocket, Socket.IO, SSE, MQTT, gRPC); observable `Protocol`;
    `IsHttp`, `IsWebSocket`, `IsSse`, `IsSocketIo`, `IsMqtt`, `IsGrpc`; `ShowsParams` (HTTP, WebSocket, SSE, Socket.IO), `ShowsHeaders`
    (all but MQTT), `ShowsBody` and `ShowsScripts` (HTTP), `ShowsAuth` (all but MQTT); `ProtocolBadge`; `ProtocolPickerEnabled`
    (`!(Session?.IsActive ?? false)`); `Session` (`ProtocolSessionViewModel?`); `ProtocolUnavailable` (true when not HTTP and `Session`
    is null; the views show `Strings.ProtocolUnavailable` "This protocol is not available in this build.").
  - Changing `Protocol`: refused while active; disposes the previous session; creates the new one from the factory and calls its `Load` with
    the current definition (so its defaults apply). URL, params, headers, auth and settings are kept.
  - Loading a definition sets `Protocol` and the session's options. `ToDefinition()` sets `Protocol` and applies `Session.ApplyTo` (HTTP
    unchanged); dirty tracking includes the protocol and the session `Changed` event.
  - `SendCommand` and code generation are disabled for non-HTTP protocols (`CanExecute`), the palette's "Generate code" entry too.
  - `Task<ProtocolTargetResult> ResolveTargetAsync(CancellationToken ct)`: `ProtocolTargetResolver.ResolveAsync(ToDefinition(),
    scopes of this request, services.Authenticator, ct)`; `IVariableSource CurrentVariables()` (same scopes) for message texts.
  - `DisposeAsync`/close: `TabsViewModel` disposes the session of a tab it closes (no prompt for an active connection).
- Strings (EN and FR): the one above, `protocol.http` "HTTP" etc. are product names (not localized).

## Out of scope

Creating protocol requests and badges in the tree (M7-43), each session (M7-47 to M7-51), views.

## Acceptance criteria

- [ ] Tests in `Yaapic.ViewModels.Tests/Requests/` with a fake factory returning a stub session: protocol switch creates and disposes
  sessions; refused while active; load and save round trip of a WebSocket request through the stub's `ApplyTo`/`Load`; dirty on protocol
  change and on session `Changed`; visible-tab flags per protocol; send and code generation disabled for non-HTTP; `ResolveTargetAsync`
  with the scopes; `ProtocolUnavailable` without a factory; closing a tab disposes its session; existing editor tests green.
- [ ] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(viewmodels): edit protocol requests in the request editor`
