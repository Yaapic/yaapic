# gRPC

A gRPC request calls a method of a gRPC service and shows the answer as JSON. Yaapic reads the service definition from the server
(server reflection) or from `.proto` files, so you do not need any generated code. It handles the four kinds of call: unary, server
streaming, client streaming and bidirectional streaming.

**Before you start:** open the Bookstore API sample workspace ([Workspace and files](Workspace-and-Files)) and start the sample servers. The
`Protocols` folder holds **Lab**, a gRPC request for the sample server at `http://127.0.0.1:5204`. That server offers the service `lab.Lab`
and answers server reflection. Its definition is in `protos/lab.proto` of the workspace.

> **Note:** In 0.5.0 the protocol views exist on Windows only. See [Platform notes](#platform-notes).

![Lab calling lab.Lab Echo: the request message on the left, the status OK (0), the time, the size and the JSON response on the right](images/22-grpc-reflection-unary.png)

## Create a request

Open the arrow next to **+** in the tab strip and select **New gRPC request**, or right-click a folder, select **New...** and pick **New gRPC
request**. [WebSocket, SSE and Socket.IO](WebSocket-SSE-and-Socket-IO#create-a-request) lists every way to create a request. A request made
from the tab strip is not saved yet: select **Save** (<kbd>Ctrl</kbd>+<kbd>S</kbd>) to write it into your workspace.

The request line holds the protocol picker, the **Service** and **Method** pickers, the kind of the method (**Unary**, **Server streaming**,
**Client streaming** or **Bidirectional streaming**), the server address and the **Invoke** button. Five tabs sit below it:

| Tab | What it holds |
|---|---|
| **Message** | The JSON message to send, the **Example** button and, for streaming calls, **Send** and **End stream** |
| **Service** | Where the service definition comes from: server reflection or `.proto` files |
| **Headers** | The metadata sent with the call |
| **Auth** | Authentication, as for the other requests (see [Authentication](Authentication)) |
| **Settings** | **Timeout (seconds, 0 = default)** |

## The server address

Type the address of the server in the URL box. `http://` opens a plain-text HTTP/2 connection (no TLS), which is what the sample server
uses, and `https://` opens a TLS connection. `grpc://` works as `http://` and `grpcs://` as `https://`. gRPC-Web is not supported.

The sample server has no TLS, so TLS was not tried against a working server. Pointing `https://127.0.0.1:5204` at the sample server fails,
and loading the service definition shows `Server reflection failed:` followed by the reason (an SSL error).

## Load the service definition

Yaapic needs the definition of the service to know the methods and the shape of their messages. Open the **Service** tab and pick where it
comes from.

### By server reflection

1. Select **Server reflection**.
2. Select **Load**. The line next to the button reads `1 services, 5 methods`, and **Load** becomes **Reload**.
3. The **Service** picker lists the services of the server (`lab.Lab`) and the **Method** picker the methods of the chosen service
   (`Echo`, `Count`, `Sum`, `Chat` and `Slow`, in the order of the server). Pick a service and a method. The kind of the method appears next to the pickers.

Select **Reload** to read the definition again, for example after the server changed. A request that already names a method (**Lab** names
`lab.Lab/Echo`) has that method selected once the definition is loaded. When the server cannot send its definition, the **Service** tab
shows `Server reflection failed:` and the reason. A server that does not offer reflection needs the `.proto` files.

### From .proto files

![The Service tab with .proto files selected, protos/lab.proto in the list and 1 services, 5 methods after Load](images/22-grpc-proto-files.png)

1. Select **.proto files**. A list of files and a list of import paths appear.
2. Select **Add .proto file**, pick the file in the dialog and select **Open**. A file inside the workspace is listed with a path
   relative to the workspace folder, for example `protos/lab.proto`. Select the cross at the end of a row to remove it.
3. If your files import others, select **Add import path** and pick the folder to search. The folder of each file is always searched
   first. Well-known types such as `google/protobuf/timestamp.proto` and `google/protobuf/wrappers.proto` need no import path: `lab.proto`
   imports both.
4. Select **Load**. The line next to the button reads `1 services, 5 methods`.
5. Pick the **Service** and the **Method**.

Selecting **Load** with no file shows `Add a .proto file or use server reflection.`

> **Note:** In 0.5.0 the lists of files and import paths do not appear when you select **.proto files** on a request that was opened from a
> file. A request created with **New gRPC request** shows them. The message box of a request opened from a file can also look empty although
> the stored message is there and **Invoke** sends it. The screenshots on this page use requests created in the app for that reason.

## Write the message

The **Message** tab holds the message of the call as JSON, in the form of the input type of the method.

- Select **Example** to fill the box with a message of the right shape. Every field has a default value: `""` for text, `0` for numbers,
  the first name of an enum, one entry in each list and map, and nested messages. When the box is not empty, Yaapic asks
  `Replace the message with an example?`: select **Continue** to replace it or **Cancel** to keep it.
- The message follows the proto3 JSON rules. Enums are written and shown by name, for example `"color": "COLOR_UNSPECIFIED"`.
- The editor closes brackets and quotes for you. Typing `{"text": "hello` gives `{"text": "hello"}`, so do not type the closing
  characters again.
- A message that is not valid JSON stops the call and shows the reason under the box, for example `Invalid JSON: ...`.

## Call a method

### Unary call

A unary call sends one message and gets one answer.

1. Load the service definition and pick `lab.Lab` and `Echo`. The kind reads **Unary**.
2. On the **Message** tab, write `{"text": "hello"}`.
3. Select **Invoke**.
4. The status appears above the answer, for example `OK (0)` in green, with the time and the size (`16 ms`, `7 B`). The **Response** tab
   shows the answer as formatted JSON, with the default values filled in (`"tags": []`, `"scores": {}`, `"color": "COLOR_UNSPECIFIED"`).

A call that ends with an error shows the status in red, with its name and its code, for example `UNIMPLEMENTED (12)` when the server does not
implement the method. The sample server does not implement `Sum` and `Slow`.

### Server streaming call

![The log of lab.Lab Count after one request and five responses: the request, five numbered responses, Status OK and Finished](images/22-grpc-server-streaming.png)

A server streaming call sends one message and gets many answers.

1. Pick `lab.Lab` and `Count`. The kind reads **Server streaming**.
2. On the **Message** tab, write `{"value": 5}`.
3. Select **Invoke**.
4. A message log replaces the response. The first row (an up arrow) is your message, then each answer is a row (a down arrow) numbered
   `#1`, `#2` and so on, as it arrives. When the server finishes, the log shows `Status OK (0)` and `Finished in 799 ms`, and the status
   above the log reads `OK (0)`.

The log behaves like the log of the other protocol tabs: filters, search, **Clear**, and a click on a row for the whole message (see
[WebSocket, SSE and Socket.IO](WebSocket-SSE-and-Socket-IO#the-message-log)).

### Client streaming call

In a client streaming call you send many messages and the server answers once, when you end the stream.

1. Pick the method. The kind reads **Client streaming**.
2. Write the first message and select **Invoke**. The call stays open and **Invoke** becomes **Cancel**.
3. Write the next message and select **Send**. Repeat for each message.
4. Select **End stream**. The server answers, and the answer and the status appear in the response pane as for a unary call.

### Bidirectional streaming call

In a bidirectional call both sides send messages for as long as the call lasts.

1. Pick `lab.Lab` and `Chat`. The kind reads **Bidirectional streaming**.
2. Write `{"text": "one"}` and select **Invoke**. The log shows your message and the answer of the server (`Chat` sends each message back).
   The call stays open, **Invoke** becomes **Cancel**, and **Send** and **End stream** appear below the message.
3. Write another message and select **Send**. The log shows it and its answer.
4. Select **End stream** to tell the server you have no more messages. The server closes the call and the log shows `Status OK (0)` and
   `Finished in ... ms`.

### Cancel a call

Select **Cancel** while a call runs. The call stops and the log shows `Status CANCELLED (1)`. In a streaming call the rows received so far
stay in the log.

## Headers, trailers and metadata

- **Headers** (request): the **Headers** tab next to **Message** is a table of key and value pairs, the metadata of the call, filled like
  the headers of an HTTP request. A badge on the tab counts the rows. Untick a row to leave it out. The keys are sent in lower case.
  Yaapic does not send `content-type`, `te`, keys that start with `grpc-` and keys that start with a colon, because the transport sets them.
- **Headers** (response): the **Headers** tab of the response lists the headers the server sent first, for example `date` and `server`.
- **Trailers**: the **Trailers** tab of the response lists the metadata the server sends after the last message. It is empty when the
  server sends none, as the sample server does.

The **Auth** tab adds an authorization header to the metadata, as for an HTTP request ([Authentication](Authentication)).

## The request file

A gRPC request is stored in `<name>.request.yaml` like any other request ([Workspace and files](Workspace-and-Files)). The `grpc` section
of **Lab** reads:

```yaml
protocol: grpc
url: http://127.0.0.1:5204
grpc:
  method: lab.Lab/Echo
  message: |
    {"text": "hello", "tags": ["a", "b"]}
```

A request that reads its definition from files adds `source: files` and the lists `protoFiles` and `importPaths`.

## What protocol requests cannot do in 0.5.0

Protocol requests have no scripts, no tests and no [Collection runner](Collection-Runner) run. gRPC-Web and message compression are not
supported.

## Platform notes

The gRPC view works on Windows only in 0.5.0. The macOS and Linux apps do not have it yet, and the screenshots on this page are from
Windows.

## See also

- [WebSocket, SSE and Socket.IO](WebSocket-SSE-and-Socket-IO)
- [MQTT](MQTT)
- [Authentication](Authentication)
- [Workspace and files](Workspace-and-Files)
