# M7-02: Spike: Grpc.Net.Client and MQTTnet under Native AOT

Status: todo
Platform: any
Depends on: none

## Goal

Check that the two packages milestone 7 plans to use publish and run under Native AOT with no IL2xxx/IL3xxx warning, and record the
numbers ADRs 0026 and 0027 rely on.

## Design decisions

- Read first: ADR 0003 (dynamic gRPC: `Grpc.Net.Client` with `Method<byte[], byte[]>`, no `Google.Protobuf` reflection),
  `docs/spikes/m6-load/` (layout and AOT settings of a throwaway spike program), `Directory.Packages.props` (central versions),
  `docs/dependencies.md`.
- Throwaway console program under `docs/spikes/m7-protocols/` (not in `Yaapic.sln`), `PublishAot=true`, latest stable
  `Grpc.Net.Client` and `MQTTnet` 5.x.
- **gRPC**: a `GrpcChannel.ForAddress` over `SocketsHttpHandler`, a `Method<byte[], byte[]>` built with
  `Marshallers.Create(b => b, b => b)`, calling (a) a unary method and (b) a server-streaming method of a test server, and (c) the
  server reflection service `grpc.reflection.v1.ServerReflection/ServerReflectionInfo` (bidi) with a hand-encoded `list_services`
  request (field 7, empty string: bytes `3a 00`). The test server is a second throwaway program (JIT, not AOT) using
  `Grpc.AspNetCore` and `Grpc.AspNetCore.Server.Reflection` with the `greet.proto` sample plus a server-streaming method.
- **MQTT**: `MqttClientFactory` client connecting to an in-process `MQTTnet.Server` broker started by the JIT test server program
  on `127.0.0.1:1883`: connect (3.1.1 and 5.0), subscribe to `spike/#`, publish QoS 0 and 1, receive both, disconnect; then `mqtts`
  is not tested (note it).
- Record for each package: version, license, IL2xxx/IL3xxx warnings of the AOT publish (must be 0), whether the AOT exe ran every
  step, the exe size with and without the package, and any `rd.xml`/`DynamicDependency` needed (must be none).
- **Decisions to record** (later cards depend on them): (1) gRPC uses `Grpc.Net.Client` (plan: yes; fallback: a hand-written
  gRPC client over `HttpClient` HTTP/2, which would need new cards); (2) MQTT uses `MQTTnet` 5.x (plan: yes; fallback: an in-house
  MQTT 3.1.1 codec over `TcpClient`/`SslStream`, which would need new cards); (3) the exact versions to pin.
- Output: `docs/spikes/m7-protocols.md` with the results table, the machine and OS, and decisions (1) to (3). **If a decision
  differs from the plan**, say so at the end of this card: the parent session then rewrites M7-04/M7-05 and marks M7-26 or M7-39
  `blocked` until replacement cards are written.

## Out of scope

Yaapic production code, adding the packages to `Directory.Packages.props` (M7-26, M7-39).

## Acceptance criteria

- [ ] The spike programs and `docs/spikes/m7-protocols.md` committed; the document gives the warnings, sizes, run results and the three
  decisions.
- [ ] `Yaapic.sln` unchanged, build still 0 warnings; no process left running (the spike, its server and broker are stopped).

## Suggested commit message

`docs(spike): check Grpc.Net.Client and MQTTnet under Native AOT`
