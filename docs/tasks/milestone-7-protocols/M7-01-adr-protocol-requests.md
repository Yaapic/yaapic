# M7-01: ADR 0024: protocol requests

Status: done
Platform: any
Depends on: none

## Goal

Write ADR 0024, the reference for how milestone 7 adds WebSocket, Server-Sent Events (SSE), Socket.IO, MQTT and gRPC requests
next to HTTP: request model, file format, editor, live sessions, message log, and what the rest of Yaapic does with them. GraphQL
and SOAP stay HTTP requests (ADR 0025, M7-03). Docs only. The decisions below are final.

## Design decisions (to record in the ADR)

- **One saved request type.** `HttpRequestDefinition` stays the only saved request record (the tree, stores, tabs, history, Runner
  and export all use it). It gains `Protocol` (`RequestProtocol`: `Http` (default), `WebSocket`, `Sse`, `SocketIo`, `Mqtt`, `Grpc`)
  and one nullable options record per protocol that needs one: `WebSocket` (`WebSocketOptions`), `SocketIo` (`SocketIoOptions`),
  `Mqtt` (`MqttOptions`), `Grpc` (`GrpcOptions`); SSE needs none. The type keeps its name (a rename touches every layer; out of
  scope). Reused by every protocol: `Id`, `Name`, `Url`, `QueryParams`, `Headers` (gRPC metadata), `Auth`, `Settings.TimeoutSeconds`
  (connect timeout, gRPC deadline) and `Scripts` (kept and saved, not run, see below). HTTP only: `Method`, `Body`,
  `Settings.FollowRedirects`, `Settings.HttpVersion`. Only the options of the current protocol are saved; the others are dropped.
- **Options considered**: (1) separate definition types and a polymorphic `CollectionNode` (rejected: changes the tree, stores,
  tabs, Runner, export and history at once); (2) a `Protocol` field plus option records (chosen); (3) one file extension per
  protocol (rejected: the workspace index, moves and Git diffs would multiply).
- **File format.** Same `<slug>.request.yaml`, still `version: 1` (additive keys, like M3 and M4). `protocol:` is written only when
  not HTTP, with the values `websocket`, `sse`, `socketio`, `mqtt`, `grpc`; one section per protocol (`websocket:`, `socketio:`,
  `mqtt:`, `grpc:`, shapes in ADRs 0026 and 0027). For a non-HTTP request `method`, `body` and the HTTP-only settings are not
  written and read back as their defaults. An older Yaapic opens such a file as a GET request (unknown keys ignored): accepted.
- **Editor.** A protocol request opens in a normal request tab (`RequestEditorViewModel`). The URL bar shows a protocol picker
  (HTTP, WebSocket, Socket.IO, SSE, MQTT, gRPC) before the method picker, which is visible for HTTP only. The editor tabs per
  protocol:

  | Protocol | Request tabs | Response area | Primary button |
  |---|---|---|---|
  | HTTP | Params, Headers, Body, Auth, Scripts, Settings (unchanged) | response panel | Send |
  | WebSocket | Message, Params, Headers, Auth, Settings | message log | Connect / Disconnect |
  | SSE | Params, Headers, Auth, Settings | message log | Connect / Disconnect |
  | Socket.IO | Message, Params, Headers, Auth, Settings | message log | Connect / Disconnect |
  | MQTT | Publish, Subscriptions, Connection, Settings | message log | Connect / Disconnect |
  | gRPC | Message, Service, Metadata, Auth, Settings | gRPC response (unary) or message log (streaming) | Invoke / Cancel |

  The Scripts tab is hidden for non-HTTP protocols; existing scripts stay in the file. Code generation is offered for HTTP only.
- **Creation.** The folder context menu, the tab strip "+" drop-down and the palette offer "New request" (HTTP, unchanged), "New
  GraphQL request", "New SOAP request", "New WebSocket request", "New Socket.IO request", "New SSE request", "New MQTT request" and
  "New gRPC request". The protocol of an open request can be changed with the picker while it is not connected; URL, params,
  headers, auth and settings are kept.
- **Badges.** The tree, the tabs and the palette show `WS`, `SSE`, `SIO`, `MQTT` or `gRPC` in place of the HTTP method for
  protocol requests (GraphQL and SOAP requests show their HTTP method).
- **Live sessions.** One live connection or call per tab. While connected, the protocol picker is disabled; other edits are allowed
  and apply at the next connect. Closing a tab closes its connection without asking; closing Yaapic closes every connection without
  asking (no confirmation, unlike Runner runs). Reconnection is manual.
- **Variables.** `{{name}}` is resolved with the same scopes as HTTP (`IVariableScopeProvider.GetScopes`, environment > collection >
  globals > dynamic) at connect time (URL, params, headers, auth, options) and at each send (message text, event name, topic,
  gRPC message). Unresolved names add a system line to the message log and never block, as for HTTP.
- **Authentication.** WebSocket, SSE, Socket.IO and gRPC authenticate their handshake request: `RequestResolver` plus
  `IRequestAuthenticator` on a synthetic request (GET; POST for gRPC) built from the URL and headers, so Basic, Bearer, API key,
  OAuth 2.0, JWT and AWS Signature v4 all work. Digest is refused with "Digest authentication is not supported for {0} requests."
  MQTT uses its own username and password (Connection tab); its Auth tab is hidden.
- **Client certificates and TLS.** The M4 certificate list applies (`IClientCertificateProvider.FindAsync` on the target URL) to
  `wss`, `https` SSE and Socket.IO, `https` gRPC and `mqtts`. Server certificates are verified by the system, as for HTTP.
- **Message log.** Each tab keeps a `MessageLog` of `SessionMessage`s: sequence number, time, direction (`Sent`, `Received`,
  `System`), label (event name, topic, SSE event type, gRPC message index), payload (text, or bytes for binary), size in bytes,
  truncated flag. 5 000 entries per tab (oldest dropped, the view says how many), payload kept up to 1 MiB per message. In memory
  only: never saved, never in the history, kept across reconnects until "Clear". Display: text; JSON pretty-printed in the detail
  pane; binary as "Binary, {n} bytes" with a hex dump of the first 4 KiB.
- **Composer formats** (WebSocket, MQTT): Text, JSON (must parse, sent as text) and Base64 (decoded, sent as binary).
- **Rest of Yaapic.** History: protocol sessions are not recorded. Runner, monitors, load tests and `yaapic-cli`: a protocol request
  in a run is `Skipped` with "{0} requests are not run by the Runner." Export: protocol requests are not exported (one report warning
  with the count). Import: unchanged. Mock-server generation skips them. Scripts and tests on protocol requests: blocked card M7-73.
- **Packages.** WebSocket (`ClientWebSocket`) and SSE (`HttpClient`) use the framework. Socket.IO is written in Core over the
  WebSocket port. MQTT and gRPC use the packages chosen by the spike M7-02 and ADRs 0026 and 0027.
- **Out of scope**: proxies, WebSocket over HTTP/2, WebSocket compression, a saved message library per request, exporting the
  message log, mocks for these protocols, GraphQL subscriptions (blocked card M7-74), WSDL import (blocked card M7-17), gRPC-Web,
  MQTT over WebSocket, AMQP and other protocols, renaming `HttpRequestDefinition`.

## Out of scope

Code, UI.

## Acceptance criteria

- [x] `docs/adr/0024-protocol-requests.md` contains every decision above (status Accepted, the three options considered, Native AOT
  notes: no reflection, framework WebSocket and HTTP APIs); `docs/adr/README.md` lists it.
- [x] No code changed; the build still has 0 warnings.

## Suggested commit message

`docs(adr): add ADR 0024 protocol requests`
