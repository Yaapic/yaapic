# M7 WinUI screenshots and runtime check

Captures of the Milestone 7 protocol views (WebSocket, SSE, Socket.IO, MQTT, gRPC, GraphQL, SOAP), taken from the Native AOT build
(`dotnet publish src/Yaapic.App.WinUI -c Release -r win-x64 -p:PublishAot=true`) while the app was **driven through UI Automation** against
local servers. The window is 1440 x 900 px (about 960 x 600 dip at the 150 % display scale of the capture machine). There is **no mockup for
any protocol view**; nothing was compared pixel by pixel with `design/mockups`, so colour and spacing judgements are those of one reviewer
reading each PNG, not of a designer.

## Regenerate

```powershell
dotnet publish src/Yaapic.App.WinUI -c Release -r win-x64 -p:PublishAot=true
dotnet build tools/screenshots/ProtocolServers -c Release
pwsh tools/screenshots/Capture-M7.ps1                 # every file; -Only <screen> for one screen, -Only french for the two French ones
```

`tools/screenshots/ProtocolServers` is a small console project (not in `Yaapic.sln`) that serves, on loopback only: HTTP `5201`
(`/graphql` with introspection and `/soap` with a SOAP 1.1 fault when `SOAPAction` is `"fail"`, both from the end-to-end `LoopbackServer`),
`5202` (`/ws/echo`, `/sse`, `/socket.io/` with the `/admin` namespace, from the end-to-end `RealtimeLoopbackServer`), an MQTT broker on `5203`
and a gRPC server with reflection (`lab.Lab`, from `lab.proto`) on `5204`. `Capture-WinUI.ps1 -Seed m7` writes a `Protocols` folder with
one request per protocol (all open as tabs), starts `ProtocolServers.exe` and kills it in its `finally` block. New steps: `value:<name>`
(debug), `Name#n` (nth element with that name) and `clickitem:@<AutomationId>:<n>` (nth item of a list, negative counts from the end).

## Screens

| File | What it shows |
|---|---|
| `new-request-menu-*` | The drop-down next to "+" in the tab strip: every kind of request (one tab open, see O4) |
| `websocket-*` | Connected to `/ws/echo`, JSON message sent twice, the echo in the log, a sent message selected (detail below) |
| `sse-*` | Three events then "Stream ended by the server", last event id shown next to the state, an event selected |
| `socketio-*` | `/admin` namespace with the auth token, `chat` event emitted with an acknowledgement, the `echo:chat` event and the `ack` in the log |
| `socketio-settings-*` | The Settings tab: path, namespace and the auth payload editor |
| `mqtt-publish-*` | Connected, `sensors/#` subscribed, `sensors/led` published with QoS 1, the message received back |
| `mqtt-subscriptions-*`, `mqtt-connection-*` | The Subscriptions and Connection tabs |
| `grpc-unary-*` | Loaded by server reflection, `lab.Lab/Echo`, response `OK (0)` with its JSON |
| `grpc-streaming-*` | `lab.Lab/Count` (server streaming, 5 messages) filling the log, status `OK (0)` |
| `graphql-*` | GraphQL body with variables, schema fetched by introspection, the explorer open |
| `soap-fault-*` | `500` answer with a SOAP 1.1 fault: the banner with its fault detail |
| `websocket-fr.png`, `grpc-fr.png` | The WebSocket and gRPC tabs in French (dark) |

Each file exists in `-dark` and `-light` (English) except the two French ones; 26 PNGs, each under 100 KB.

## Defects fixed by this card

- **F1. Every protocol tab opened as the plain HTTP editor** under Native AOT: Params/Body/Scripts tabs, an empty Protocol picker, no Message
  tab, no message log, no gRPC response. Cause (found by logging the swallowed exception): `set_ItemsSource` threw `ArgumentException`
  (0x80070057) because the message log detail (`SelectedDetails`) and the WebSocket/MQTT format and version combo boxes were bound to
  `IReadOnlyList<T>` (the stowed-exception family documented in `ListMap.Entries`). WinUI swallows an exception thrown inside a dependency
  property callback, so the editor kept its first (HTTP) layout without any error. Fixed with `ListMap.Entries`, the new
  `ListMap.MessageFormats` and `ListMap.Lines`.
- **F2. The message log toolbar clipped the Clear button** at the default width (the search box had a fixed width of 240 dip); it now
  shrinks (80 to 240 dip).
- **F3. Message log rows were announced by their class name** (`Yaapic.ViewModels.Protocols.MessageRowViewModel`) by UI Automation;
  `MessageRowViewModel.ToString()` now returns the time and the preview.

## Defects left open

- **O1. The code editors of the panes built in code do not paint**: the WebSocket Message editor, the Socket.IO arguments editor (which
  also gets no height), the MQTT payload editor and the gRPC message editor show an empty box. The text is there (UI Automation reads
  the `Editor` value `{"hello": "world"}`, and Send sends it), the vertical scroll bar is drawn, but no text and no line numbers. The same
  `CodeEditorView` declared inline in the request editor (Socket.IO auth payload, GraphQL query and variables, response and message detail)
  paints correctly. Typing into the box could not be confirmed visually, so the streaming capture uses a seeded request with the message
  already set. Needs a debugging session with the editor control; not a one-line fix.
- **O2. The MQTT payload editor is a sliver** (about 24 px) between the QoS row and Publish at the default window height.
- **O3. gRPC header row at the default width**: the URL box shrinks to two characters (`ht`) and the method kind label is cut
  (`Server streamin`).
- **O4. Seven open tabs**: titles are cut to two or three characters and the "+" and drop-down buttons of the tab strip footer are pushed
  outside the window (the popup then opens off the right edge, which is why `new-request-menu` is taken with one tab). With eight tabs the
  strip scrolls and shows arrows. The tab view footer layout needs a decision (minimum tab width, or the buttons out of the strip).
- **O5. The log and its detail get little room**: below the request pane at the default size the log shows two rows and the JSON detail
  is cut off. The side-by-side layout (Layout button in the status bar) shows the detail and the highlighting properly.
- **O6. GraphQL body layout**: the Schema toggle overlaps the query header, the query line is cut at the editor edge, and the schema
  explorer lists `Query` twice in its first rows (roots and types) before the other type; browsing a type was not driven.
- **O7. SOAP fault banner height**: banner and collapsed fault detail take about a third of the response area at the default size, which
  leaves no room for the body below it.
- **O8. TabView close button name**: UI Automation names it in the Windows language ("Fermer l'onglet") although the app runs in English;
  it is a system string of the tab view.
- **O9. The search box of the log toolbar is narrow** at the default width (the placeholder is cut), a consequence of the F2 fix.

## What was driven and what was not

Driven through UI Automation on the Native AOT build: new-request drop-down; WebSocket connect, send twice (JSON), echo in the log, row
selection with the JSON detail (side-by-side layout); SSE connect, three events, end of stream, last event id; Socket.IO connect to the
`/admin` namespace with the auth token, emit with acknowledgement, Settings tab; MQTT connect, publish with QoS 1, received message, the
Subscriptions and Connection tabs; gRPC load by reflection, unary Echo with the JSON response, server-streaming Count; GraphQL fetch of
the schema by introspection; SOAP request with a fault answer.

**Not driven** (the matching acceptance boxes of M7-53, M7-57, M7-58 and M7-59 stay unticked): 6 000 messages scrolling, the filter chips
and the search, the hex and truncated-text details; WebSocket disconnect and reconnect; gRPC from `.proto` files, cancel, trailers
and metadata; sending the GraphQL query, invalid variables, browsing a type and back; the "New SOAP request" template and a normal
SOAP answer without a banner; Socket.IO with a wrong token; MQTT subscriptions edited from the UI; keyboard use; the narrow and the
minimum window size; comparison with a design sheet.
