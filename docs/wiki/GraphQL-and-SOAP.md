# GraphQL and SOAP

GraphQL and SOAP requests are ordinary HTTP requests with a little extra help. A GraphQL request has a query editor, a variables editor and a
schema explorer. A SOAP request starts from an XML envelope and shows a banner when the server answers with a fault. Everything else works as
for any HTTP request: headers, auth, scripts, the [Collection runner](Collection-Runner), history and
[code generation](Code-Generation-and-JWT-Decoder).

**Before you start:** open the Bookstore API sample workspace ([Workspace and files](Workspace-and-Files)) and start the sample servers. The
`Protocols` folder holds **Users query**, a GraphQL request for `http://127.0.0.1:5201/graphql`. The same server answers SOAP requests at
`http://127.0.0.1:5201/soap`.

> **Note:** In 0.6.0 the schema explorer and the SOAP fault banner exist on Windows only. See [Platform notes](#platform-notes).

![Users query: the GraphQL body with the query, the variables and the operation name Q](images/23-graphql-body.png)

## GraphQL

### Create a request

Use any of these ways. [WebSocket, SSE and Socket.IO](WebSocket-SSE-and-Socket-IO#create-a-request) lists every way to create a request.

- Open the command palette (<kbd>Ctrl</kbd>+<kbd>K</kbd>) and run **New GraphQL request**.
- Select the arrow next to **+** in the tab strip, then **New GraphQL request**.
- Right-click a folder, select **New...** and pick **New GraphQL request**.

The new request is a `POST` with the **GraphQL** body already selected. A request made from the tab strip or the palette is not saved yet:
select **Save** (<kbd>Ctrl</kbd>+<kbd>S</kbd>) to write it into your workspace.

You can also turn any HTTP request into a GraphQL request: open its **Body** tab and select **GraphQL** next to **None**, **Raw** and the
other body kinds.

### Write and send a query

1. Open **Users query**, or create a new request and type the URL in the URL box, for example `http://127.0.0.1:5201/graphql`.
2. Open the **Body** tab. The **Query** editor holds the query, for example `query Q($id: ID!) { user(id: $id) { name } }`.
3. Write the variables in the **Variables** editor as a JSON object, for example `{ "id": "1" }`. Leave it empty when the query takes none.
4. Type the **Operation name** under the editors when the query holds several operations, for example `Q`. Leave it empty otherwise.
5. Select **Send** (<kbd>Ctrl</kbd>+<kbd>Enter</kbd>).

Yaapic sends one JSON body with the keys `query`, `variables` and `operationName`. It leaves out `variables` when the editor is empty and
`operationName` when the box is empty, and it adds the header `Content-Type: application/json` unless you set that header yourself.

![The response of the query: status 200 OK and the JSON the sample server returned](images/23-graphql-response.png)

The response appears below the request and works as any other response ([Working with responses](Working-with-Responses)). The sample
server does not run queries: it answers with the body it received, so the response shows your query, variables and operation name back. A
real server answers with `data` or `errors`.

### Invalid variables

The variables must be a JSON object. When they are not, nothing is sent. The response area shows **No response** and a message such as
`GraphQL variables must be a JSON object:` followed by the parser's reason.

### Fetch and browse the schema

![The schema explorer after fetching the schema, showing the Query type with its user field](images/23-graphql-schema-explorer.png)

The schema explorer reads what the server knows about its types. It is on the right of the **Query** editor, under the **Schema** button.

1. Open the **Body** tab of the GraphQL request. If the explorer is hidden, select **Schema** to show it.
2. Select **Fetch schema**. Yaapic sends the standard introspection query to the URL of the request, with its headers and auth. The count
   appears next to the button, for example `2 types`.
3. Pick a type in the list. The explorer shows its name, its description and its fields, each with its type and its arguments, for example
   `user : User (id: ID)`.
4. Select a blue type name in a field, for example User, to open that type. Select **Back** to return to the list.

The list starts with the root types (`Query`, and `Mutation` and `Subscription` when the server has them) and goes on with every type of the
schema, so a root type can appear twice in the list. The schema stays in memory for the tab only and is not saved. When the server cannot send its schema, the explorer shows `Could not load the schema:` and the reason, for example the
status the server answered with.

> **Note:** The explorer is for reading. Yaapic does not complete queries from the schema.

### What GraphQL requests cannot do in 0.6.0

GraphQL subscriptions are not supported. A GraphQL request sends queries and mutations over HTTP.

## SOAP

A SOAP request is a `POST` with an XML body and two headers. Yaapic has no special body kind for it: the template fills them in for you.

### Create a SOAP request

1. Open the command palette (<kbd>Ctrl</kbd>+<kbd>K</kbd>) and run **New SOAP request**, or select the arrow next to **+** and pick
   **New SOAP request**, or right-click a folder, select **New...** and pick it.
2. Type the URL of the service in the URL box, for example `http://127.0.0.1:5201/soap`.

The request starts with this envelope in its **Body** tab (a raw XML body) and these headers:

```xml
<?xml version="1.0" encoding="utf-8"?>
<soap:Envelope xmlns:soap="http://schemas.xmlsoap.org/soap/envelope/">
  <soap:Header/>
  <soap:Body>
  </soap:Body>
</soap:Envelope>
```

| Header | Value |
|---|---|
| `Content-Type` | `text/xml; charset=utf-8` |
| `SOAPAction` | `""` |

Write your operation inside `soap:Body`, and put the action of the operation in the `SOAPAction` header, between quotes. The template is
SOAP 1.1. For SOAP 1.2 edit the envelope namespace and set the `Content-Type` header to `application/soap+xml` yourself.

### Send and read a fault

1. Select **Send**. The sample server answers `200 OK` with a small envelope that holds `<Pong />`.
2. Open the **Headers** tab and change the value of `SOAPAction` to `"fail"` (with the quotes).
3. Select **Send** again. The sample server answers `500 Internal Server Error` with a SOAP fault.

![A SOAP request answered with a fault: the banner SOAP fault: soap:Server: Boom with its detail, status 500](images/23-soap-fault.png)

When the answer is XML and its body holds a SOAP `Fault`, a red banner appears at the top of the response: `SOAP fault:` followed by the
fault code and the fault text, here `soap:Server: Boom`. Select **Fault detail** to open the detail of the fault, here `<err>E42</err>`. The
full XML stays in the **Body** tab below the banner.

> **Note:** In 0.6.0 the banner and its detail take about a third of the response area at the default window size. Drag the splitter
> between the request and the response up to see the body under it.

### What SOAP requests cannot do in 0.6.0

WSDL import is not available. Write the envelope by hand or paste it from the documentation of the service.

## Platform notes

The schema explorer and the SOAP fault banner work on Windows only in 0.6.0, and the screenshots on this page are from Windows. On macOS and
Linux GraphQL and SOAP requests are sent like any HTTP request, with the body kinds and the template described above, and the response
shows the JSON or the XML without the explorer or the banner.

## See also

- [Sending HTTP requests](Sending-HTTP-Requests)
- [Working with responses](Working-with-Responses)
- [WebSocket, SSE and Socket.IO](WebSocket-SSE-and-Socket-IO)
- [Import and export](Import-and-Export)
