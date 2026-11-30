# M7-69: End-to-end tests: gRPC

Status: done
Platform: any
Depends on: M7-52

## Goal

Drive gRPC requests through the real shell and adapters against a Kestrel gRPC server with reflection.

## Design decisions

- Read first: M7-39 (the test server and its test-only packages), M7-50, M7-51, M7-67 (scenario style).
- `tests/Yaapic.Infrastructure.Tests/EndToEnd/Milestone7GrpcEndToEndTests.cs`, a Kestrel h2c server on a free loopback port with
  `Grpc.AspNetCore.Server.Reflection` and a test service (`.proto` under the test project: unary `Echo`, server-streaming `Count`, client
  streaming `Sum`, bidi `Chat`; messages using nested messages, repeated, a map, an enum, `google.protobuf.Timestamp` and a wrapper; the
  service checks an `authorization` metadata value for one method):
  - load by reflection and by `.proto` files (the test `.proto` copied into the temporary workspace; relative path saved);
  - `Example` then edit, invoke `Echo`: response JSON equals the request (defaults emitted), status `OK (0)`, trailers present;
  - Bearer auth from a variable reaches the server; without it the status is `UNAUTHENTICATED (16)`;
  - `Count` fills the log with N messages and the final status; `Sum` with three sends then End stream gives the sum; `Chat` interleaves;
  - a 1 s deadline on a slow method gives `DEADLINE_EXCEEDED`; Cancel gives `CANCELLED`;
  - the request file on disk has the `grpc` section.
  Keep the class under 30 s.

## Out of scope

Other protocols, UI tests.

## Acceptance criteria

- [x] The test class passes locally and in the CI configuration (loopback only); no port left open afterwards.
- [x] Architecture tests green, 0 warnings, all tests green.

## Suggested commit message

`test: add end-to-end tests for gRPC`
