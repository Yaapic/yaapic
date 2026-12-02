# Spike M7-02: Grpc.Net.Client and MQTTnet under Native AOT

Programs: [`docs/spikes/m7-protocols/`](m7-protocols/) (throwaway, not in `Yaapic.sln`, own empty `Directory.Build.props` and
`Directory.Packages.props`).

- `client/`: AOT console program (`PublishAot=true`, `IsAotCompatible`, trim and AOT analyzers, `TreatWarningsAsErrors`).
  `-p:Mode=none|grpc|mqtt|both` selects the packages, to measure the exe size per package.
- `server/`: JIT ASP.NET Core test server. Hosts gRPC over h2c on `127.0.0.1:5000` (`greet.proto` sample with `SayHello` unary
  and `SayHelloStream` server streaming, plus server reflection) and an in-process `MQTTnet.Server` broker on `127.0.0.1:1883`.

Usage: `dotnet run -c Release` in `server/`, then `dotnet publish -c Release -r win-x64 -p:Mode=both` in `client/` and run
`Client.exe` (exit code 0 means every step passed).

## Machine

13th Gen Intel Core i7-13700H, Windows 11 10.0.26300, .NET SDK 11.0.100, `win-x64`.

## Results

| package | version | license | IL2xxx/IL3xxx warnings | AOT exe ran every step | exe size with | `rd.xml` / `DynamicDependency` |
|---------|---------|---------|-----------------------:|------------------------|--------------:|--------------------------------|
| `Grpc.Net.Client` | 2.85.0 | Apache-2.0 | 0 | yes | 5.33 MiB (5593088 B) | none |
| `MQTTnet` | 5.2.0.1603 | MIT (`LICENSE` file in the package) | 0 | yes | 5.60 MiB (5876224 B) | none |
| both | | | 0 | yes | 6.76 MiB (7093248 B) | none |

Baseline exe without either package: 0.88 MiB (924160 B). So `Grpc.Net.Client` adds about 4.4 MiB, `MQTTnet` about 4.7 MiB, both
together about 5.9 MiB.

Steps run by the AOT exe against the test server (all OK):

- gRPC: `GrpcChannel.ForAddress` over `SocketsHttpHandler`, `Method<byte[], byte[]>` with `Marshallers.Create(b => b, b => b)`;
  (a) unary `greet.Greeter/SayHello`, (b) server-streaming `SayHelloStream` (3 messages), (c) bidirectional
  `grpc.reflection.v1.ServerReflection/ServerReflectionInfo` with the hand-encoded `list_services` request (`3a 00`); the
  response lists `greet.Greeter`.
- MQTT: `MqttClientFactory` client, connect with protocol 3.1.1 and with 5.0, subscribe to `spike/#` at QoS 1, publish QoS 0 and
  QoS 1, both received, disconnect.

Notes: `mqtts` (TLS) was not tested. gRPC ran over cleartext HTTP/2 (h2c); TLS goes through the same `SocketsHttpHandler` that
the HTTP transport already uses. No process was left running (server and broker stopped, ports 1883 and 5000 free).

## Decisions

1. **gRPC uses `Grpc.Net.Client`**, as planned. No hand-written HTTP/2 client is needed.
2. **MQTT uses `MQTTnet` 5.x**, as planned. No in-house MQTT codec is needed.
3. **Versions to pin** (for M7-26 and M7-39, in `Directory.Packages.props`): `Grpc.Net.Client` 2.85.0, `MQTTnet` 5.2.0.1603.

No decision differs from the plan, so M7-04 and M7-05 need no rewrite and M7-26 and M7-39 stay `todo`.
