# ADR 0025: GraphQL and SOAP over HTTP

Status: Accepted

See also: [ADR 0024](0024-protocol-requests.md) (protocol requests). Milestone 7 cards implement this ADR; it is their reference.

## Context

GraphQL and SOAP both travel over HTTP. Yaapic gives them extra help (a GraphQL body and schema explorer, a SOAP template and fault
display) while they stay ordinary HTTP requests, so scripts, the Runner, history, auth, certificates and code generation work
unchanged.

## Options considered

GraphQL:

1. **A separate protocol with its own definition and session.** Rejected: duplicates everything HTTP already does (auth, scripts,
   history, Runner, code generation).
2. **A new HTTP body kind (chosen).**

SOAP:

1. **A new body kind.** Rejected: a SOAP request is raw XML plus two headers; a kind adds nothing to send it.
2. **A template on a raw XML body (chosen).**

## Native AOT notes

No reflection. The GraphQL body is built with `Utf8JsonWriter` and the variables validated with `JsonDocument`; the introspection
result is read with `JsonDocument`; SOAP faults are read with `XmlReader`. No serializer over arbitrary types.

## Decision

### GraphQL

- **Body kind.** New `BodyKind.GraphQl`. `RequestBody.Text` holds the query; two new members `GraphQlVariables` (JSON text, default
  `""`) and `GraphQlOperationName` (default `""`), part of equality. Factory `RequestBody.GraphQl(query, variables, operationName)`.
- **File.** `body: { type: graphql, text: |, variables: |, operationName: name }` (`variables` and `operationName` omitted when
  empty).
- **Sending.** `{{variables}}` are substituted in the query and the variables text first. The body sent is compact JSON
  `{"query":q,"variables":v,"operationName":o}`: `variables` omitted when blank, embedded as parsed JSON when it parses as a JSON
  object or `null`; `operationName` omitted when empty. Content type `application/json` unless the user set a `Content-Type`
  header. Variables that are not a JSON object make the send fail before anything is sent, with the new
  `SendFailureKind.InvalidBody` and "GraphQL variables must be a JSON object: {0}". A method without a body (GET, HEAD...) sends no
  body, as for the other kinds (GraphQL over GET query parameters is out of scope). "New GraphQL request" creates a POST with an
  empty GraphQL body.
- **Scripts** see a GraphQL body as the built JSON text, like a raw JSON body.
- **Schema explorer.** "Fetch schema" sends the standard introspection query (constant text in Core, `ofType` nested 7 levels) as a
  POST to the request URL with its headers and auth, through `RequestSender` (no scripts, not recorded in the history). It reads
  `data.__schema` into a `GraphQlSchema` (types with kind, name, description, fields with arguments and type references, input
  fields, enum values, the query, mutation and subscription root names). Shown read-only per tab, kept in memory, never saved: the
  root operations first, then every type, with a search box. A non-2xx status, invalid JSON or `errors` without `data` shows
  "Could not load the schema: {0}". Query autocompletion and inserting fields are out of scope.
- **Editor.** The query is plain text in the code editor (GraphQL highlighting only if LoomEditor ships a GraphQL grammar;
  otherwise plain text); the variables box uses JSON highlighting.
- **Import and export.** Postman `mode: graphql`, Insomnia `application/graphql` bodies and Bruno `body:graphql` and
  `body:graphql:vars` now import as GraphQL bodies (the M5 "converted to a JSON body" info lines go away). Export: Postman
  `mode: graphql`, Insomnia `application/graphql`, Bruno `body: graphql`; OpenAPI exports the built JSON body as an
  `application/json` example.
- **Code generation** uses the built JSON body (no change in the generators).

### SOAP

- **No new body kind.** "New SOAP request" creates a POST with a raw XML body holding a SOAP 1.1 envelope skeleton and the headers
  `Content-Type: text/xml; charset=utf-8` and `SOAPAction: ""`. SOAP 1.2 requests are written by hand (`application/soap+xml`).
- **Envelope skeleton** (1.1):
  ```xml
  <?xml version="1.0" encoding="utf-8"?>
  <soap:Envelope xmlns:soap="http://schemas.xmlsoap.org/soap/envelope/">
    <soap:Header/>
    <soap:Body>
    </soap:Body>
  </soap:Envelope>
  ```
- **Fault display.** When a response body is XML (`Content-Type` contains `xml`, or the trimmed body starts with `<`) and its root
  is a SOAP 1.1 (`http://schemas.xmlsoap.org/soap/envelope/`) or 1.2 (`http://www.w3.org/2003/05/soap-envelope`) `Envelope` whose
  `Body` holds a `Fault`, the response panel shows a banner "SOAP fault: {code}: {reason}". 1.1: `faultcode`, `faultstring`; 1.2:
  `Code/Value` (plus `Subcode/Value` after a `/`), the first `Reason/Text`. Parsed with `XmlReader` (DTD prohibited, no resolver),
  bodies over 10 MiB are not inspected.
- **WSDL import**: blocked card M7-17 (product decision).

### Out of scope

GraphQL over GET, query autocompletion, GraphQL subscriptions (blocked card M7-74), WSDL import (blocked card M7-17), SOAP 1.2
template, WS-Security helpers.
