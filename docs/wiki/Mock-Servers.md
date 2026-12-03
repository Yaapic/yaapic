# Mock servers

A mock server is a small HTTP server inside Yaapic that answers with canned responses. Use it to try a client before the real API
exists, to test how your requests behave on a `403` or a slow answer, or to share a fake API with your team.

**Before you start:** open the Bookstore API sample workspace ([Workspace and files](Workspace-and-Files)) and select the `local`
environment. The workspace holds a mock server named **Bookstore**.

A mock server listens on `127.0.0.1` only, so nothing else on your network can reach it. It runs only while Yaapic is open and is never
started at launch. Closing Yaapic stops every mock server.

![The Mock servers view with the Bookstore server running, its four routes and the request log](images/18-mock-servers-overview.png)

## Open the view

Select **Mock servers** in the rail on the left, or choose **Mock servers** in the command palette (<kbd>Ctrl</kbd>+<kbd>K</kbd>). The
list on the left holds the servers of the workspace with their port, the editor in the middle shows the selected server and its
routes, and the **Requests** log on the right lists what the server received. When a server is running, the status bar shows
**Mocks: 1 running** (the number changes with the servers that run).

## Create a mock server

1. In the **Mock servers** view, select **New mock server**. A server named **Mock server** appears in the list. Rename it in **Name**.
2. Set the **Port**. It must be between 1024 and 65535. The default is 3000.
3. Select **Add route** (the **+** above the routes) and fill in the route, see [Routes](#routes).
4. Select **Save**, then **Start**.

The address of the server, `http://127.0.0.1:3000` for port 3000, is shown under **Name**. Select **Copy URL** to copy it. **Stop**
stops the server. If another program already uses the port, the start fails with **Port 3000 is already in use.** Change the port and
start again.

### Create a mock server from a folder

1. Open the collection tree, right-click a folder and select **Create a mock server...**.
2. Yaapic creates a server named after the folder, for example **Health mock**, selects it and shows **Created 2 routes (0 duplicates
   skipped).**

Each request of the folder becomes a route with the request's method and path (the scheme, the host and a leading `{{variable}}` are
removed, `{{name}}` segments become `:name`, the query is dropped), the status `200`, the header `Content-Type: application/json` and the
body `{}`. Requests that would repeat the same method and path are skipped, and the message counts them. Edit the routes afterwards to
give them realistic answers.

The server is stored in your workspace as `mocks/<name>.mock.yaml`, so it travels with the workspace in Git. Do not put secrets in it.

## Routes

A route answers one kind of request. Select a route in the list to edit it below the list.

| Field | What it does |
|---|---|
| Check box | Turns the route on or off. A route that is off never answers |
| **Name** | A label, shown in the request log and in the `404` explanation |
| **Method** | `GET`, `POST`, `PUT`, `PATCH`, `DELETE`, `HEAD`, `OPTIONS` or `ANY` |
| **Path** | Starts with `/`. Use `:name` or `{name}` for one segment that is captured, and `*` as the last segment for the rest of the path |
| **Status** | The status code, from 100 to 599 |
| **Delay (ms)** | How long the server waits before it answers, from 0 to 60000 |
| **Headers** | The response headers, each with its own check box |
| **Body** | The response body |

The buttons above the list add, duplicate and delete the selected route and move it up or down.

The server tries the routes from top to bottom and the **first** enabled route whose method and path match (and whose conditions are
met, see below) answers. The path is compared without the query string and without a trailing `/`. Segments are case-sensitive. A
`HEAD` request also matches a `GET` route and gets the headers without the body.

### Templates

The body and the header values can contain these tokens:

| Token | Value |
|---|---|
| `{{params.id}}` | The captured path parameter `id` |
| `{{query.name}}` | The first value of the query parameter `name` |
| `{{headers.name}}` | The request header `name` (the name is not case-sensitive) |
| `{{body}}` | The request body as text |
| `{{$guid}}` | A new GUID |
| `{{$timestamp}}` | The Unix time in seconds |
| `{{$isoTimestamp}}` | The current time in ISO 8601 |
| `{{$randomInt}}` | A random integer |

A `params`, `query` or `headers` name that is missing becomes an empty text. Any other unknown token stays as written. For example, the
**List books** route of the sample answers `GET /books?page=2` with `"page": "2"`.

### CORS

With **Allow cross-origin requests (CORS)** selected (the default), every response carries `Access-Control-Allow-Origin: *`. A browser
preflight `OPTIONS` request that matches no `OPTIONS` route gets `204` with the allow headers.

## Route conditions

By default a route matches on method and path only. A **condition** makes it match only when a part of the request has a given value.
This lets one endpoint answer in several ways.

![The conditions of the GET /books/:id route: the path parameter id equals 1 and the Authorization header equals Bearer demo-token](images/18-mock-servers-conditions.png)

1. Select a route. Under its headers, the **Conditions** table lists its conditions. The route list shows **2 condition(s)** on a route
   that has some.
2. Select **Add condition**. A new row appears with the source **Header**, an empty name and the operator **equals**.
3. Choose the **source**, type the **name**, choose the **operator** and type the **value**. The check box at the start of the row turns
   the condition on or off. The bin button deletes it.
4. Select **Save**.

| Source | What it reads | Name |
|---|---|---|
| **Query parameter** | The values of a query parameter | The parameter name |
| **Header** | The values of a request header | The header name (not case-sensitive) |
| **Body** | The request body | A JSON path such as `user.id` or `items[0].sku`, or empty for the whole text of the body |
| **Path parameter** | A parameter captured by the route path | The parameter name, for example `id` |

| Operator | The condition is met when |
|---|---|
| **equals** | A value equals the text you typed |
| **does not equal** | No value equals it (also met when the value is absent) |
| **contains** | A value contains it |
| **does not contain** | No value contains it (also met when the value is absent) |
| **matches regex** | A value matches the regular expression |
| **is present** | The value exists (the **Value** field is not used) |
| **is missing** | The value does not exist (the **Value** field is not used) |

Comparisons are case-sensitive; start a regular expression with `(?i)` to ignore the case. A regular expression is not anchored, so write
`^...$` to match the whole value. A JSON path reads the body as JSON whatever its `Content-Type`; a body that is not JSON, or a path that
does not exist, gives no value. Numbers are compared as text, so `1.0` does not equal `1`.

**All enabled conditions of a route must be met** (they are combined with AND). For OR, write two routes.

### Walk through: 200 with the token, else 403

The **Bookstore** server answers `GET /books/:id` with two routes:

1. **Get book (authorised)** has two conditions: the path parameter `id` equals `1`, and the header `Authorization` equals
   `Bearer demo-token`. It answers `200` with the book.
2. **Get book (else)** has no condition and answers `403` with `{"error": "Forbidden"}`.

Because the first matching route wins, the route with conditions must be above the route without any. The route without conditions is
the "else".

To try it:

1. Select **Mock servers** in the rail, select **Bookstore** and select **Start**.
2. Open the collection tree with the rail, then press <kbd>Ctrl</kbd>+<kbd>T</kbd> to open a new request.
3. Type `http://127.0.0.1:3000/books/1` in the URL field and select **Send**. The answer is `403 Forbidden`: no `Authorization`
   header, so the conditions of the first route fail and the second route answers.
4. Open the **Auth** tab, choose **Bearer Token** in the **Type** list and type `demo-token` in **Token**. Select **Send**. The answer
   is `200 OK` with `"title": "The Example Engine"`.

### Pick a route with a header

A client can force a route, whatever the conditions say, with a request header:

| Request header | Effect |
|---|---|
| `x-mock-response-name` | The first route that matches method and path and has this name (not case-sensitive) answers |
| `x-mock-response-code` | The first route that matches method and path and has this status answers |

When both are present, the name is tried first. If no route is selected by the header, the normal matching applies. The conditions of the
selected route are not checked.

Try it: in the new request of the walk through, remove the token, open the **Headers** tab, add the header `x-mock-response-name` with
the value `Get book (authorised)` and select **Send**. The answer is `200 OK` without any token.

### When no route matches

If no enabled route matches the method and the path, the answer is `404` with `{"error":"No mock route matches GET /path"}`.

If at least one route matched the method and the path but its conditions were not met, the `404` body also lists the names of those
routes in `unmetConditions`, so you can see why:

![The Yaapic response pane with a 404 whose body lists the route Get book (authorised) in unmetConditions](images/18-mock-servers-404-explained.png)

To see it, clear the check box of **Get book (else)**, select **Save**, and send `GET /books/1` without a token again.

### Errors found at Save

Yaapic refuses to save a server with a route that cannot work, and shows the message under the **Save** button: an empty name for a
query, header or path condition, a header name that is not valid, a JSON path that is not valid, or a regular expression that does not
compile. A regular expression is also checked while you type, and the error appears under the condition. A `regex` that takes more than
100 ms on a value counts as not matching.

## Save and revert

Your edits are not applied until you save them.

![The Mock servers view after an edit: a dot on the server and on the route, and the Save button, Revert button and Unsaved changes in the bar below](images/18-mock-servers-unsaved.png)

- After an edit, **Save** and **Revert** become available and **Unsaved changes** appears next to them. A dot marks the server in
  the list and each route that you changed.
- Select **Save** to write the server file. A running server uses the saved routes from its next request. If you changed the port of
  a running server, it restarts on the new port.
- Select **Revert** to drop the edits and reload the saved server.
- If you select another server, or close Yaapic, while edits are unsaved, Yaapic asks **Save changes to 'Bookstore'?** with **Save**,
  **Don't save** and **Cancel**.

In 0.5.0 the same **Save changes** prompt can also appear right after you select **Save**, and the editor goes blank. The changes are
already written. Select **Don't save**, then select the server in the list again.

## Request log

The **Requests** column on the right lists the requests that the selected server received, newest first: the time, the method, the
path, the status, the name of the route that answered (or **no match**) and the duration.

![The request log with a 200 answered by Get book (authorised) and a 403 answered by Get book (else)](images/18-mock-servers-request-log.png)

Select an entry to read the request headers below the list. The log keeps the last 500 requests of each server in memory. **Clear**
empties it, and it is lost when the server stops.

## Limits

- No HTTPS and no HTTP/2: a mock server speaks plain HTTP/1.1.
- A request line plus headers can be 64 KiB at most, with at most 100 headers. A body can be 10 MiB at most (`413` above that).
- A server reads a request for 30 seconds at most. This also closes idle keep-alive connections.
- A server accepts 100 open connections at a time. A connection above that gets `503` and is closed, and those answers are not in the log.
  Close or reuse connections in a client that makes many requests.
- Matching on anything but method, path and the conditions above is not available.

## Platform notes

Route conditions and the **Save** / **Revert** bar are available on Windows only in 0.5.0. The mock servers themselves, their routes and
the request log run on every operating system.

## See also

- [Collections, folders and history](Collections-Folders-and-History)
- [Authentication](Authentication)
- [Collection runner](Collection-Runner)
- [Load tests](Load-Tests)
- [Workspace and files](Workspace-and-Files)
