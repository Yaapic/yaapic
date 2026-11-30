# M7-05: ADR 0027: gRPC

Status: todo
Platform: any
Depends on: M7-01, M7-02

## Goal

Write ADR 0027, which confirms ADR 0003 (dynamic gRPC without generated code) and settles the open points: schema sources, the
`.proto` parser scope, descriptor decoding, the JSON mapping, streaming and the file section. Docs only. The decisions below are final.

## Design decisions (to record in the ADR)

- **Transport.** `Grpc.Net.Client` (version from the spike M7-02) with `Method<byte[], byte[]>` and pass-through marshallers; one
  `GrpcChannel` per call target over a `SocketsHttpHandler` (client certificate added when the provider finds one), HTTP/2 only,
  max send and receive message 16 MiB. No `Google.Protobuf` (reflection). URL `http://` (h2c) or `https://`; `grpc://` and `grpcs://`
  are aliases. gRPC-Web is out of scope.
- **Layers.** Pure Core code in `Yaapic.Core.Grpc`: wire reader/writer, schema model, `.proto` tokenizer and parser, schema builder
  (imports, well-known types), descriptor decoder, JSON encoder and decoder, example generator, reflection client, `GrpcSession`.
  Ports: `IGrpcInvoker` (byte-array calls of the four kinds) and `IProtoSourceReader` (reads `.proto` text). Adapters in
  `Yaapic.Infrastructure.Grpc`.
- **Schema sources** (per request): `reflection` (default) or `files`. Reflection: `grpc.reflection.v1.ServerReflection` first,
  `grpc.reflection.v1alpha.ServerReflection` when the first answers `UNIMPLEMENTED`; `list_services`, then `file_containing_symbol`
  per service, following `dependency` names with `file_by_filename` until every file is known. Files: a list of `.proto` paths
  (relative paths resolve against the workspace root) and a list of import directories (the folder of each file is always searched
  first). The schema is cached per tab in memory; "Reload" reads it again.
- **`.proto` scope.** `syntax` (`proto2`, `proto3`; `edition` refused with "Protobuf editions are not supported"), `package`,
  `import` (and `import public`, `import weak` treated as plain), `option` (ignored), `message` (nested messages and enums, fields
  with `optional`/`repeated`/`required`, scalar types, message and enum references resolved with the protobuf scoping rules,
  `map<K,V>`, `oneof`, `reserved`, `extensions` ignored, field options: `json_name` used, `packed` used, others ignored), `enum`
  (values, `allow_alias`), `service` with `rpc Name (stream? In) returns (stream? Out)` and an optional options block, `//` and `/* */`
  comments, adjacent string literal concatenation. `extend` blocks and `group` fields are skipped with a warning. Errors carry
  "{file}:{line}:{column}: {message}".
- **Well-known types.** `google/protobuf/` `any`, `duration`, `empty`, `field_mask`, `struct`, `timestamp`, `wrappers` ship as
  embedded `.proto` text (BSD-3-Clause, listed in `docs/dependencies.md`) and resolve before the import directories.
- **JSON mapping** (proto3 JSON): output field names are the `json_name` (lowerCamelCase); input accepts the `json_name` or the
  proto name. 64-bit integers are output as strings and accepted as strings or numbers; `NaN`, `Infinity`, `-Infinity` as strings;
  bytes as standard base64 (input also accepts URL-safe); enums output by name (unknown numbers as numbers), accepted by name or
  number; repeated as arrays; maps as objects with string keys. **Output emits default values** for scalar, repeated (`[]`) and map
  (`{}`) fields; message fields not present on the wire are omitted; of a `oneof`, only the set member. Unknown fields are skipped.
  Well-known types: `Timestamp` as RFC 3339 UTC text, `Duration` as `"1.5s"`, wrappers as their value, `Empty` as `{}`,
  `Struct`/`Value`/`ListValue` as plain JSON, `FieldMask` as `"a.b,c"`, `Any` as `{"@type": url, "value": base64}` (not the
  standard embedded form; documented).
- **Wire.** Varint, zigzag (`sint32/64`), fixed32/64, length-delimited; packed repeated scalars decoded in both forms; encoded packed
  for proto3 and for proto2 fields with `[packed=true]`. Groups (wire types 3 and 4) are skipped when decoding and cannot be encoded.
- **Calls.** Method full name `package.Service/Method`. Metadata: the enabled headers (keys lower-cased; `-bin` keys base64-decoded;
  `content-type`, `te`, `grpc-*` and `:`-prefixed keys skipped with a system line) plus the auth header. Deadline:
  `Settings.TimeoutSeconds` (0: none). Unary: the response pane shows the JSON response, status name and code, status message, time,
  size, response headers and trailers. Server streaming: each response is a `Received` log message ("#1", "#2"...), then the final
  status. Client streaming and bidi: the composer sends one message per "Send", "End stream" completes the request side; responses as
  above. "Cancel" cancels the call (`CANCELLED`). Errors (`RpcException`) show the status name, code and message.
- **Example message.** "Example" fills the composer with a JSON object of the input type: every field with its default (strings `""`,
  numbers `0`, bools `false`, enums the first value name, bytes `""`), nested messages recursively up to depth 3 (deeper: `{}`),
  repeated fields with one element, maps with one `"key"` entry, of a `oneof` the first member only.
- **File.** `grpc: { source: reflection, protoFiles: [ protos/greet.proto ], importPaths: [ protos ], method: greet.Greeter/SayHello,
  message: | }` (`source` omitted when `reflection`, empty lists omitted).
- **Not in**: scripts and tests on gRPC calls (M7-73), Runner support, gRPC-Web, compression, server-side mocks.

## Out of scope

Code, UI.

## Acceptance criteria

- [ ] `docs/adr/0027-grpc.md` contains every decision above (status Accepted; options considered from ADR 0003 plus, for `.proto`
  files: an in-house parser, shelling out to `protoc`, reflection only; Native AOT notes); ADR 0003 status becomes
  "Accepted, detailed by ADR 0027"; `docs/adr/README.md` lists both.
- [ ] No code changed; the build still has 0 warnings.

## Suggested commit message

`docs(adr): add ADR 0027 gRPC`
