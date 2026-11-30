# M7-43: ViewModel: new protocol requests, badges and palette entries

Status: todo
Platform: any
Depends on: M7-16, M7-42

## Goal

Create GraphQL, SOAP, WebSocket, Socket.IO, SSE, MQTT and gRPC requests from the tree, the tab strip and the palette, and show protocol
badges (ADR 0024, "Creation", "Badges").

## Design decisions

- Read first: ADR 0024; `src/Yaapic.ViewModels/Collections/CollectionTreeViewModel.cs` (`NewRequestAsync`), `CollectionNodeViewModel.cs`
  (`MethodText`), `Tabs/TabsViewModel.cs` (`NewTab`, `OpenAsNew`), the palette command source (M2-62) and how it lists commands,
  M7-16 (`SoapTemplate`).
- `src/Yaapic.ViewModels/Protocols/NewRequestChoice.cs`: enum `Http`, `GraphQl`, `Soap`, `WebSocket`, `SocketIo`, `Sse`, `Mqtt`, `Grpc`;
  `NewRequestFactory.Create(NewRequestChoice choice, string name)`: `Http` = `HttpRequestDefinition.Create(name)`; `GraphQl` = POST with
  `RequestBody.GraphQl("")`; `Soap` = `SoapTemplate.Create(name)`; the others = `HttpRequestDefinition.Create(name, protocol)`;
  `string Title(NewRequestChoice)` = the localized menu text.
- `CollectionTreeViewModel.NewRequestOfKindCommand` with `NewRequestArgs(CollectionNodeViewModel? Parent, NewRequestChoice Kind)`: same
  flow as `NewRequestAsync` (prompt for the name, save in the folder, open) with the factory. `NewRequestAsync` stays (HTTP).
- `TabsViewModel.NewTab(NewRequestChoice choice)` opens an unsaved tab with `NewRequestFactory.Create(choice, Strings.RequestNewName)`
  (existing default name); `NewTab()` keeps creating HTTP.
- Palette: one command per choice except `Http` (already there), ids `palette.newGraphQl`, `palette.newSoap`, `palette.newWebSocket`,
  `palette.newSocketIo`, `palette.newSse`, `palette.newMqtt`, `palette.newGrpc`, each opening a new tab.
- Badges: `CollectionNodeViewModel.MethodText` returns `Protocol.Badge()` for non-HTTP requests (HTTP unchanged); new
  `CollectionNodeViewModel.Protocol`; the editor's tab title and the palette request items use the same rule.
- Strings (EN and FR): `request.newGraphQl` "New GraphQL request", `request.newSoap` "New SOAP request", `request.newWebSocket` "New
  WebSocket request", `request.newSocketIo` "New Socket.IO request", `request.newSse` "New SSE request", `request.newMqtt` "New MQTT
  request", `request.newGrpc` "New gRPC request", `request.newMenu` "New...", and the palette texts (same wording).

## Out of scope

Views (M7-54, M7-61).

## Acceptance criteria

- [ ] Tests: the factory for each choice (method, body, protocol, options, SOAP headers); tree command saves in the chosen folder and opens it
  (fake dialog answers the name, cancel creates nothing); `NewTab(choice)`; palette lists and runs the seven commands; badges in the tree
  and palette for each protocol and unchanged for HTTP, GraphQL and SOAP.
- [ ] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(viewmodels): create protocol requests`
