# WebSocket, SSE and Socket.IO

These three request kinds keep a connection open and show every message in a log. Use a **WebSocket** request to talk to a WebSocket server,
an **SSE** request to follow a stream of server-sent events, and a **Socket.IO** request to emit events to a Socket.IO server and read what
it sends back.

**Before you start:** open the Bookstore API sample workspace ([Workspace and files](Workspace-and-Files)). Its `Protocols` folder holds
the requests used on this page: **Echo socket**, **Event stream** and **Admin socket**. They talk to the sample servers on `127.0.0.1`
port `5202`, so start the sample servers first.

> **Note:** In 0.6.0 the protocol views exist on Windows only. See [Platform notes](#platform-notes).

## Create a request

Use any of these ways. Each one offers the same kinds: **New request** (HTTP), **New GraphQL request**, **New SOAP request**,
**New WebSocket request**, **New Socket.IO request**, **New SSE request**, **New MQTT request** and **New gRPC request**.

- Select the arrow next to **+** in the tab strip, then pick a kind. A new tab opens with an empty URL and the name **New Request**.
- Right-click a folder in the collection tree, select **New...**, pick a kind, type a name and select **OK**. The request is created in
  that folder.
- Open the command palette (<kbd>Ctrl</kbd>+<kbd>K</kbd>) and run **New WebSocket request**, **New Socket.IO request** or
  **New SSE request**.

![The new-request menu next to the plus button, listing every kind of request](images/20-realtime-new-request-menu.png)

A request made from the tab strip or the palette is not saved yet: select **Save** (<kbd>Ctrl</kbd>+<kbd>S</kbd>) to write it into your
workspace. A protocol request is stored like any other, in `<name>.request.yaml`; see [Workspace and files](Workspace-and-Files).

## What the three have in common

Every protocol tab has the same layout.

| Part | What it does |
|---|---|
| Protocol picker and URL | The kind of request and the address. A `{{variable}}` in the URL is replaced from the active environment ([Environments and variables](Environments-and-Variables)). The picker is locked while the tab is connected |
| State | **Disconnected**, **Connecting...**, **Connected** or **Disconnecting...** |
| **Connect** / **Disconnect** | Opens or closes the connection. Nothing reconnects by itself: if the connection drops, select **Connect** again |
| **Params**, **Headers**, **Auth**, **Settings** tabs | Query parameters, headers sent with the opening request, authentication (see [Authentication](Authentication)) and options such as the timeout. WebSocket and Socket.IO also have a **Message** tab |
| Message log | Every message, in time order, with the connection events |

**Settings** holds a timeout in seconds; `0` uses the default of 30 seconds for the connection.

> **Note:** For a WebSocket, headers that the handshake sets itself (`Host`, `Connection`, `Upgrade` and `Sec-WebSocket-*`) are not sent.
> The log tells you with a line such as `Header Connection was not sent: the WebSocket handshake sets it.`

### Connect and disconnect

1. Open the request and check the URL.
2. Select **Connect**. The state changes to **Connecting...**, then **Connected**, and the log shows a line such as
   `Connected to ws://127.0.0.1:5202/ws/echo in 12 ms`.
3. Select **Disconnect** when you are done. The log shows **Disconnected**.

When the connection fails, the log shows `Could not connect:` followed by the reason, and the HTTP status when the server answered one.
When the server closes the connection or the connection is lost, the log says so, for example `Connection lost: ...`.

### The message log

The log sits below the request, or beside it when you use the side-by-side layout. The log keeps at most 5,000 messages per tab; when it
is full the oldest messages are removed and a note tells you how many. Each row shows a direction arrow (up for **Sent**, down for
**Received**, an information mark for **System** lines such as connect and disconnect), the time, a short preview and the size.

| Control | What it does |
|---|---|
| **All**, **Sent**, **Received**, **System** | Show only that kind of message. The counter reads, for example, `1 of 4 messages` |
| **Search messages** | Keeps the messages that contain the text |
| **Clear** | Empties the log |
| Selecting a row | Shows the message in full below the list. JSON is formatted and coloured, text is shown as it is and binary data is shown as a hex dump |
| **Copy** | Copies the selected message |

The detail of a message above 1 MiB is cut at 1 MiB and says so.

To give the log more room, select the layout button in the status bar (**Switch request layout**, or **Toggle request layout** in the
palette) to put the log beside the request.

> **Note:** At the default window width of 0.6.0 the search box of the log is narrow and the **Clear** button can be cut at the right
> edge in the side-by-side layout. Make the window wider if you need them.

## WebSocket

![Echo socket connected, with two JSON messages sent and echoed in the message log and one message selected](images/20-realtime-websocket.png)

The WebSocket request holds a URL starting with `ws://` or `wss://` (`http://` and `https://` are converted) and one message to send.

1. Open **Echo socket** in the `Protocols` folder. Its URL is `ws://127.0.0.1:5202/ws/echo`.
2. Select **Connect**.
3. On the **Message** tab, pick the **Format** of the message: **Text** (sent as it is), **JSON** (sent as text) or **Base64** (decoded
   and sent as binary data).
4. Write the message in the box, for example `{"hello": "world"}`, and select **Send**. The row appears in the log with an up arrow, and
   the server answers with the same text, which appears with a down arrow.
5. Select a row to see the message in full.

The **Settings** tab has **Subprotocols**: a comma-separated list, for example `graphql-transport-ws, json`, offered to the server when
you connect. When the server picks one, the connected line of the log names it, for example `(subprotocol json)`.

> **Note:** In 0.6.0 the message box of a request opened from a file can look empty although the stored message is there and **Send**
> sends it. A request created with **New WebSocket request** shows what you type. Select **Send** to be sure of what goes out and check
> the **Sent** row in the log.

## SSE

![Event stream after the server sent three events and closed the stream, with the last event id shown next to the state](images/20-realtime-sse.png)

An SSE request opens a plain HTTP request that stays open while the server sends events. SSE has no message to send, so the tab has no
**Message** tab and no composer.

1. Open **Event stream**. Its URL is `http://127.0.0.1:5202/sse`.
2. Select **Connect**.
3. The log shows one row per event, labelled with the event name (`alpha`, `beta`, `gamma`) followed by its data (`one`, `two`, `three`).
   Select a row to see the data in full and the event id.
4. When the server ends the stream, the log shows **Stream ended by the server** and the state goes back to **Disconnected**.

Next to the state, **Last event id** shows the id of the last event received, for example `Last event id: 3`.

**To resume a stream:** select **Connect** again on the same tab. Yaapic sends the last event id to the server in a `Last-Event-ID`
header, and a server that supports it continues after that event. The sample server answers a second connection with a new event, `resume`,
whose id is `4`, and the log keeps the earlier messages. A tab that has never received an id sends no header.

Yaapic does not reconnect by itself when the stream ends or breaks. The server must answer with the content type `text/event-stream`;
otherwise the log shows `Could not connect: Server answered ...` and the first part of the body.

## Socket.IO

![The log of Admin socket after an emit with acknowledgement: the sent chat event, the echoed event and the acknowledgement](images/20-realtime-socketio.png)

A Socket.IO request speaks Socket.IO version 5 (Engine.IO 4) over a WebSocket. It does not use HTTP long polling.

1. Open **Admin socket**. Its URL is `http://127.0.0.1:5202`. `http(s)://` and `ws(s)://` both work.
2. Select the **Settings** tab and check the connection options.
3. Select **Connect**. The log shows `Connected to ... (sid ...)`.
4. On the **Message** tab, check the **Event** name (`chat`) and the **Arguments (JSON)** (`["hi"]`).
5. Select **Expect acknowledgement** to ask the server to acknowledge the event, then select **Emit**.
6. The log shows the event you sent (`chat #1 ["hi"]`), the event the server sent back (`echo:chat ["hi"]`) and the acknowledgement
   (`ack 1 ["ok"]`).

![The Settings tab of Admin socket with the path, the namespace /admin and the auth payload](images/20-realtime-socketio-settings.png)

| Field (**Settings** tab) | What it does | Default |
|---|---|---|
| **Path** | The path of the Socket.IO endpoint on the server | `/socket.io/` |
| **Namespace** | The namespace to join | `/` |
| **Auth payload (JSON)** | A JSON object sent to the server when you join the namespace, for example `{"token":"secret"}`. A value that is not a JSON object stops the connection with `the auth payload must be a JSON object` | empty |
| **Timeout** | Seconds to wait for the connection, `0` for the default | `0` |

| Field (**Message** tab) | What it does |
|---|---|
| **Event** | The event name. **Emit** stays unavailable until the tab is connected, and an empty name shows `Enter an event name.` |
| **Arguments (JSON)** | An array is sent as several arguments, any other JSON value as a single argument, and an empty box sends none. Invalid JSON shows `The arguments are not valid JSON` |
| **Expect acknowledgement** | Asks the server to acknowledge the event. The answer appears as `ack <number>` with the data the server returned |

Events from the server appear as received rows named after the event, with their arguments as a JSON array. When the server asks for an
acknowledgement of one of its events, Yaapic answers it for you with no data. If the server refuses the connection, for example because of
the auth payload or the namespace, the log shows `Could not connect:` and the message of the server.

When you select **Disconnect**, the log shows **Disconnected**. When the server leaves the namespace first, it shows
**Disconnected by the server**.

Binary Socket.IO packets are not supported: the log shows `Binary Socket.IO packets are not supported.` and ignores them.

## What protocol requests cannot do in 0.6.0

Protocol requests have no scripts, no tests and no [Collection runner](Collection-Runner) run.
Reconnection is manual.

## Platform notes

The WebSocket, SSE and Socket.IO views work on Windows only in 0.6.0. The macOS and Linux apps do not have them yet, and the screenshots
on this page are from Windows.

## See also

- [Sending HTTP requests](Sending-HTTP-Requests)
- [Authentication](Authentication)
- [Environments and variables](Environments-and-Variables)
- [MQTT](MQTT)
- [gRPC](gRPC)
