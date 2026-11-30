# M7-70: End-to-end tests: GraphQL and SOAP

Status: done
Platform: any
Depends on: M7-14, M7-15, M7-52

## Goal

Drive GraphQL and SOAP requests through the real shell against the loopback server, and check the GraphQL import and export round trips.

## Design decisions

- Read first: M7-12, M7-45, M7-46, M5-66 (round-trip tests), `tests/Yaapic.Infrastructure.Tests/EndToEnd/LoopbackServer.cs` (add routes
  there if missing: `/graphql` answering the M7-13 introspection fixture for an introspection query and echoing the parsed body otherwise;
  `/soap` answering a SOAP 1.1 fault with status 500 when the `SOAPAction` is `"fail"`, a normal envelope otherwise).
- `tests/Yaapic.Infrastructure.Tests/EndToEnd/Milestone7GraphQlSoapEndToEndTests.cs`:
  - GraphQL: a new GraphQL request with `{{var}}` in the query and variables sends the expected JSON body and `Content-Type`; invalid
    variables fail before sending (the server sees nothing); a JavaScript post-response test reads the response; the send is in the history;
    the schema explorer loads the fixture and the introspection is **not** in the history; the request runs in the Runner.
  - SOAP: "New SOAP request" with the URL set; the normal answer shows no banner; `SOAPAction: "fail"` shows the fault banner and detail.
  - Round trips: a GraphQL request exported to Postman, Insomnia and Bruno and imported back keeps query, variables (and the operation name
    for Insomnia).

## Out of scope

UI tests.

## Acceptance criteria

- [x] The test class passes locally and in the CI configuration (loopback only); no port left open afterwards.
- [x] Architecture tests green, 0 warnings, all tests green.

## Suggested commit message

`test: add end-to-end tests for GraphQL and SOAP`
