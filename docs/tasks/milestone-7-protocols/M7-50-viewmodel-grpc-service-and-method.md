# M7-50: ViewModel: gRPC service definition and method picker

Status: done
Platform: any
Depends on: M7-36, M7-38, M7-42

## Goal

The first half of `GrpcSessionViewModel`: schema source, `.proto` files, loading the schema, choosing the method, the message and its
example (ADR 0027, "Schema sources", "Example message").

## Design decisions

- Read first: ADR 0027; M7-31 (`ProtoSchemaLoader`), M7-36, M7-38 (`GrpcReflectionClient`), M7-37 (`GrpcMetadata`), M7-42;
  `IDialogService.PickFileAsync` and `PickFolderAsync` (M2-10, M5-49).
- `src/Yaapic.ViewModels/Protocols/GrpcSessionViewModel.cs(RequestEditorViewModel editor, ProtocolServices services, IDialogService dialogs)`:
  - `Source` (`GrpcSchemaSource`, + `static Sources`), `ProtoFiles` and `ImportPaths` (`ObservableCollection<string>`);
    `AddProtoFileCommand` (`PickFileAsync` with a `*.proto` filter; a path inside `services.WorkspaceRoot` is stored relative with `/`
    separators), `RemoveProtoFileCommand(path)`, `AddImportPathCommand` (`PickFolderAsync`, same relative rule), `RemoveImportPathCommand`.
  - `LoadSchemaCommand` (async): reflection -> `editor.ResolveTargetAsync` (auth headers), `GrpcMetadata.From`, `GrpcReflectionClient`
    over `services.Grpc`; files -> `ProtoSchemaLoader` over `services.Protos` (with no file: `SchemaError` = `Strings.GrpcNoProtoFiles`
    "Add a .proto file or use server reflection."). `IsLoadingSchema`, `SchemaError`, `SchemaStatus` (`Strings.GrpcSchemaStatus(services,
    methods)` "{0} services, {1} methods"), `ProtoSchema? Schema` (memory only).
  - `Services` (full names, sorted), `SelectedService`, `Methods` of it (`GrpcMethodRowViewModel`: `Name`, `KindText`), `SelectedMethod`;
    `MethodName` (the saved `pkg.Service/Method` text: set by the selection; on load it selects the matching method once a schema is loaded,
    and is kept as text otherwise). `MethodKindText`: `Strings.GrpcUnary` "Unary", `GrpcServerStreaming` "Server streaming",
    `GrpcClientStreaming` "Client streaming", `GrpcBidi` "Bidirectional streaming".
  - `Message` (multi-line JSON); `ExampleCommand` (enabled with a selected method; replaces `Message` with `ProtoExampleGenerator.Generate`,
    asking `ConfirmAsync` first when `Message` is not blank).
  - `ApplyTo`/`Load` map `GrpcOptions`; edits raise `Changed`. Changing the source, files or import paths clears `Schema`.
  - `ProtocolSessionFactory` gets the `Grpc` case (the call half comes in M7-51; until then `PrimaryCommand` is disabled).
- Strings (EN and FR): the ones above plus `grpc.service` "Service", `grpc.method` "Method", `grpc.source` "Service definition",
  `grpc.reflection` "Server reflection", `grpc.protoFiles` ".proto files", `grpc.addProto` "Add .proto file", `grpc.importPaths`
  "Import paths", `grpc.addImportPath` "Add import path", `grpc.loadSchema` "Load", `grpc.reload` "Reload", `grpc.example` "Example",
  `grpc.replaceMessage` "Replace the message with an example?".

## Out of scope

Invoking (M7-51), views.

## Acceptance criteria

- [x] Tests in `Yaapic.ViewModels.Tests/Protocols/` with `FakeGrpcInvoker` (reflection answers) and `InMemoryProtoSourceReader`: load by
  reflection and by files; errors shown; services and methods listed with kinds; saved method selected after load; relative paths stored;
  example generation with and without confirmation; options round trip; schema cleared when the source changes.
- [x] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(viewmodels): pick gRPC services and methods`
