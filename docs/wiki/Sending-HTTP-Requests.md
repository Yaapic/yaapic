# Sending HTTP requests

This page covers everything on the request side of an HTTP request: the method and URL, query parameters, headers, the body, the
per-request settings, and how to send, cancel and save.

**Before you start:** open a workspace ([Workspace and files](Workspace-and-Files)). The examples use the Bookstore API sample workspace
and its `local` environment, where `{{baseUrl}}` points to `http://127.0.0.1:5200`.

## Method and URL

![The query parameters authorId and page typed in the URL bar and listed in the Params table](images/05-sending-params-sync.png)

The URL bar sits under the request name. From left to right it holds the protocol picker (**HTTP**), the method picker and the URL box.

The method picker lists `GET`, `POST`, `PUT`, `PATCH`, `DELETE`, `HEAD` and `OPTIONS`. Each method has its own colour, which the tab and
the collection tree reuse.

Use `{{name}}` anywhere in the URL, headers and body to insert a variable. Yaapic highlights a variable in green when the active
environment defines it. See [Environments and variables](Environments-and-Variables).

## Query parameters

The URL and the **Params** tab always show the same parameters.

1. Select the URL box and type `{{baseUrl}}/api/books?authorId=1&page=1`.
2. Select the **Params** tab. It lists `authorId` and `page`, and its label shows the count (**Params 2**).
3. Change a value in the table. The URL updates as you type.

Each row has a checkbox. Clear it to keep the parameter in the table but leave it out of the URL and out of the request; select it again
to put it back. Select the cross at the end of a row to delete it. Type in the empty last row to add a parameter.

## Headers

![The Headers table with Accept and User-Agent enabled and X-Api-Version disabled](images/05-sending-headers.png)

The **Headers** tab is a table of keys and values, like **Params**. Values can hold `{{variables}}`. The label shows how many headers are
enabled (**Headers 2** above).

1. Select the **Headers** tab.
2. Type a name and a value in the empty last row, for example `Accept` and `application/json`.
3. Clear the checkbox of a row to stop sending that header without deleting it.

## Body

Select the **Body** tab, then choose a kind. A dot next to **Body** shows that the request has a body.

| Kind | What it sends |
|---|---|
| **None** | No body |
| **Raw** | The text you type, with a content type chosen from the picker at the end of the row |
| **GraphQL** | A GraphQL query and its variables. See [GraphQL and SOAP](GraphQL-and-SOAP) |
| **x-www-form-urlencoded** | A table of keys and values, sent as `application/x-www-form-urlencoded` |
| **form-data** | A table of text and file fields, sent as `multipart/form-data` |
| **Binary** | The content of one file |

`GET` requests show **GET requests are sent without a body** instead of the body kinds.

### Raw

![The raw body of the Create book request: a JSON document and the JSON content type picker](images/05-sending-body-raw-json.png)

1. Select **Raw**.
2. Open the content type picker at the end of the row and choose **JSON**, **Text**, **XML**, **HTML** or **JavaScript**.
3. Type the body in the editor. It highlights the syntax of the chosen type and accepts `{{variables}}`.

Yaapic sends the matching `Content-Type` header unless you add one yourself in the **Headers** tab.

### x-www-form-urlencoded

Select **x-www-form-urlencoded** and fill the key and value table. Yaapic encodes the pairs for you.

### form-data

![The form-data body of Upload cover with a text field and a file field](images/05-sending-body-form-data.png)

1. Select **form-data**.
2. Type a name in the **KEY** column, choose **Text** or **File** in the **TYPE** column, and fill the **VALUE** column.
3. For a **File** field, select **Browse** and choose the file. Yaapic reads it when you send.

Try it with **Upload cover (form-data)** in the **Books** folder: it sends the text field `title` and a file field `cover`.

### Binary

Select **Binary**, then **Select file** and choose the file to send as the whole body. The box shows **No file selected** until you
choose one.

## Auth

The **Auth** tab sets the credentials of the request. It starts on **None**. See [Authentication](Authentication).

## Request settings

The **Settings** tab holds three options that apply to this request only.

![The HTTP version list with Automatic, HTTP/1.1, HTTP/2 and HTTP/3 (experimental)](images/05-sending-settings.png)

| Setting | What it does | Default |
|---|---|---|
| **Follow redirects** | Follows `3xx` redirects automatically. Turn it off to see the redirect response itself | On |
| **Timeout (seconds, 0 = default)** | Stops waiting for the response after this many seconds. `0` uses the application default of 30 seconds | `0` |
| **HTTP version** | The protocol version to ask for | **Automatic (HTTP/1.1 or HTTP/2)** |

The **HTTP version** list offers **Automatic (HTTP/1.1 or HTTP/2)**, **HTTP/1.1**, **HTTP/2** and **HTTP/3 (experimental)**.
**HTTP/3 (experimental)** is greyed out on a machine without QUIC support, and the request then uses HTTP/2. The version the server
actually used appears with the response ([Working with responses](Working-with-Responses)).

## Send, cancel and save

1. Select **Send** or press <kbd>Ctrl</kbd>+<kbd>Enter</kbd>. The response appears below the request.
2. To stop a request that is still running, select **Cancel** or press <kbd>Esc</kbd>. The response pane then shows **No response** and
   **Request canceled**.

![The Slow request while it is sending: the Cancel button and the Sending state of the response pane](images/05-sending-in-progress.png)

While a request is in flight, **Send** turns into **Cancel** and the response pane shows **Sending**. To try it, open **Slow request** in
the **Books** folder: the server waits 1.5 seconds before it answers.

### Unsaved changes

Any change to a request puts a dot on its tab and next to **Save**. Press <kbd>Ctrl</kbd>+<kbd>S</kbd> to write the request to the
workspace.

If you close a tab that has unsaved changes, Yaapic asks **Save changes to 'Create book'?** with three choices:

- **Save** writes the changes and closes the tab.
- **Don't save** discards the changes and closes the tab.
- **Cancel** keeps the tab open.

You can send a request without saving it first: Yaapic sends what the editor shows.

## See also

- [Getting started](Getting-Started)
- [Working with responses](Working-with-Responses)
- [Environments and variables](Environments-and-Variables)
- [Authentication](Authentication)
- [GraphQL and SOAP](GraphQL-and-SOAP)
