# Working with responses

The response pane shows what the server sent back: the status, the body, the headers, how long each phase took, and how the response
differs from the previous one.

**Before you start:** open a workspace ([Workspace and files](Workspace-and-Files)) and send a request
([Sending HTTP requests](Sending-HTTP-Requests)). The examples use the Bookstore API sample workspace.

## Status, time and size

![Pretty JSON body of List books with the 200 OK status, the time and the size above it](images/06-responses-pretty-json.png)

After you send a request, the top right corner of the response pane shows three values:

- The status code and its reason phrase, for example **200 OK**. The colour tells the family at a glance: green for `2xx`, amber for `4xx` and red for `5xx`.
- The total time in milliseconds.
- The size of the body, for example `622 B`.

## Body: Pretty and Raw

The **Body** tab shows the response body in an editor with line numbers and syntax highlighting.

- **Pretty** indents the body and highlights it. It works for JSON and XML. Open **Books as XML** in the **Books** folder and send it to see
  an XML document.
- **Raw** shows the text exactly as the server sent it.

Next to the switch, two buttons act on the body:

| Button | What it does |
|---|---|
| **Copy response body** | Copies the whole body to the clipboard |
| **Save response to file** | Asks for a file name and writes the body to it |

A body that is not text, such as an image, is not shown. The pane shows **Binary content** with its size instead.

## Response headers

![The four response headers of List books: Date, Server, Transfer-Encoding and Content-Type](images/06-responses-headers.png)

Select the **Headers** tab to list the headers of the response, one name and value per row. The label shows how many there are
(**Headers 4** above).

## Error states

A response with a `4xx` or `5xx` status is still a response: you get its status, headers and body.

![The 404 Not Found response of Get missing book with its JSON error body](images/06-responses-not-found.png)

1. Open **Get missing book** in the **Books** folder and select **Send**.
2. The status turns amber and reads **404 Not Found**. The body holds the error message of the server: `Book 999 not found`.

For a server error, create a new request with <kbd>Ctrl</kbd>+<kbd>T</kbd>, type `{{baseUrl}}/api/status/500` and select **Send**. The
status turns red and reads **500 Internal Server Error**.

When no response arrives at all, the pane shows **No response** and the reason instead of a status. This happens when:

- Nothing listens on the address. Send `http://127.0.0.1:5299/api/books` to see it.
- The request times out, or you cancel it.

The reason text comes from the operating system, so on a machine that does not use English it can appear in the language of the system.

## Timing

![The Timing tab of List books: the HTTP version, a new connection and the five phases](images/06-responses-timing.png)

Select the **Timing** tab. It starts with the HTTP version the server used (**HTTP/1.1** above), then says whether the request opened a
**New connection** or reused one, and shows the total time. Each phase has a bar, and its duration on the right.

| Phase | What it measures |
|---|---|
| **DNS lookup** | Resolving the host name. A numeric address such as `127.0.0.1` takes about 0 ms |
| **TCP connect** | Opening the connection |
| **TLS handshake** | The secure handshake. It shows **n/a** for a plain `http` address |
| **Waiting (TTFB)** | From sending the request to the first byte of the response |
| **Download** | From the first byte to the end of the body |

When Yaapic reuses a connection from an earlier request, it does not open a new one, so the connection phases have nothing to measure. The
tab then says **Connection reused** and lists only **Waiting (TTFB)** and **Download**. Send **List books** twice to see this.

Behind a proxy, Yaapic cannot time the DNS, connect and TLS phases. Waiting and download are still measured. Timings are not saved in the
history.

## Diff

The **Diff** tab compares the current response with an earlier one. It shows what changed in the body and in the headers.

![The Diff tab after Stock level was sent twice: the stock value 12 removed and 9 added](images/06-responses-diff.png)

1. Open **Stock level** in the **Books** folder and select **Send** twice. The server returns a different stock level each time.
2. Select the **Diff** tab. The summary reads **1 added, 1 removed, 0 header changes**, and the changed line is marked in red (the old
   value) and green (the new value).

The list next to **Pin as baseline** chooses what to compare against:

- **Previous response** compares with the response before this one in the same tab.
- **Pinned baseline** compares with a response you keep. Select **Pin as baseline** to keep the current response. A line next to the
  buttons then reads **Baseline pinned at** and the time, and **Unpin baseline** removes it.

The previous response and the baseline are kept only while the tab is open. The history does not store response bodies, so you cannot
compare with a request from the history.

Three switches change the comparison:

| Switch | What it does | Default |
|---|---|---|
| **Ignore whitespace** | Ignores spaces at the start and end of lines | Off |
| **Ignore volatile headers** | Hides headers that change on every response, such as `Date` and `X-Request-Id` | On |
| **Show unchanged lines** | Shows every line instead of folding long unchanged runs | Off |

When the two responses are identical, the tab says **No differences**. Only text bodies up to 1 MB are compared: for anything else the
tab says **Too large or binary to compare**.

## Tests

When a script of the request defines tests, a **Tests** tab appears between **Headers** and **Timing** with the results. See [Scripting](Scripting).

## See also

- [Sending HTTP requests](Sending-HTTP-Requests)
- [Code generation and JWT decoder](Code-Generation-and-JWT-Decoder)
- [Scripting](Scripting)
- [Collections, folders and history](Collections-Folders-and-History)
