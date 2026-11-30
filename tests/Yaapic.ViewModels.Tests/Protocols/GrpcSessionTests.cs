using Yaapic.Core.Grpc.Wire;
using Yaapic.Core.Http;
using Yaapic.Domain.Http;
using Yaapic.TestDoubles;
using Yaapic.ViewModels.Protocols;
using Yaapic.ViewModels.Requests;

namespace Yaapic.ViewModels.Tests.Protocols;

public sealed class GrpcSessionTests
{
    private const string Proto = """
        syntax = "proto3";
        package t;
        message Req { string name = 1; }
        message Res { int32 n = 1; }
        service Svc {
          rpc Get (Req) returns (Res);
          rpc Watch (Req) returns (stream Res);
          rpc Upload (stream Req) returns (Res);
          rpc Chat (stream Req) returns (stream Res);
        }
        service Alpha { rpc Ping (Req) returns (Res); }
        """;

    private readonly FakeGrpcInvoker _invoker = new();
    private readonly InMemoryProtoSourceReader _protos = new();
    private readonly FakeDialogService _dialogs = new();

    private (RequestEditorViewModel Editor, GrpcSessionViewModel Session) Create(GrpcOptions? options = null, string root = "")
    {
        var services = new ProtocolServices(
            new FakeWebSocketConnector(), new FakeSseConnector(), new FakeMqttConnector(), _invoker, _protos,
            new FakeRequestAuthenticator(), TimeProvider.System, root);
        var editor = RequestEditorViewModel.FromDefinition(
            HttpRequestDefinition.Create("g", RequestProtocol.Grpc) with { Url = "http://localhost:5000", Grpc = options ?? GrpcOptions.Default },
            new RequestSender(new FakeHttpTransport((_, _) => throw new NotSupportedException())),
            new FakeVariableScopeProvider(),
            protocols: new ProtocolSessionFactory(services, _dialogs));
        return (editor, Assert.IsType<GrpcSessionViewModel>(editor.Session));
    }

    private static GrpcOptions Files(params string[] files) =>
        GrpcOptions.Default with { Source = GrpcSchemaSource.Files, ProtoFiles = files };

    // Reflection wire messages, as in the Core tests.
    private static void Str(ProtoWireWriter w, int field, string value)
    {
        w.WriteTag(field, WireType.LengthDelimited);
        w.WriteString(value);
    }

    private static void Sub(ProtoWireWriter w, int field, Action<ProtoWireWriter> body)
    {
        w.WriteTag(field, WireType.LengthDelimited);
        var inner = w.BeginLengthDelimited();
        body(inner);
        inner.EndLengthDelimited();
    }

    private static byte[]? ReflectionServer(byte[] request)
    {
        var reader = new ProtoWireReader(request);
        reader.TryReadTag(out var number, out _);
        var w = new ProtoWireWriter();
        if (number == 7)
        {
            Sub(w, 6, l => Sub(l, 1, s => Str(s, 1, "t.Svc")));
            return w.ToArray();
        }

        var file = new ProtoWireWriter();
        Str(file, 1, "main.proto");
        Str(file, 2, "t");
        Sub(file, 4, m => Str(m, 1, "Req"));
        Sub(file, 6, s =>
        {
            Str(s, 1, "Svc");
            Sub(s, 2, m => { Str(m, 1, "Get"); Str(m, 2, ".t.Req"); Str(m, 3, ".t.Req"); });
        });
        Str(file, 12, "proto3");
        Sub(w, 4, r =>
        {
            r.WriteTag(1, WireType.LengthDelimited);
            r.WriteBytes(file.ToArray());
        });
        return w.ToArray();
    }

    [Fact]
    public async Task Loads_the_schema_from_files_and_lists_services_and_methods_with_their_kinds()
    {
        _protos.Add("a.proto", Proto);
        var (_, session) = Create(Files("a.proto"));

        await session.LoadSchemaCommand.ExecuteAsync(null);

        Assert.Equal("", session.SchemaError);
        Assert.Equal(["t.Alpha", "t.Svc"], session.Services);
        Assert.Equal("2 services, 5 methods", session.SchemaStatus);
        session.SelectedService = "t.Svc";
        Assert.Equal(
            [("Chat", "Bidirectional streaming"), ("Get", "Unary"), ("Upload", "Client streaming"), ("Watch", "Server streaming")],
            session.Methods.Select(m => (m.Name, m.KindText)));
        session.SelectedMethod = session.Methods[3];
        Assert.Equal("t.Svc/Watch", session.MethodName);
        Assert.Equal("Server streaming", session.MethodKindText);
    }

    [Fact]
    public async Task Loads_the_schema_by_reflection()
    {
        _invoker.Call.Responder = ReflectionServer;
        var (_, session) = Create();

        await session.LoadSchemaCommand.ExecuteAsync(null);

        Assert.Equal("", session.SchemaError);
        Assert.Equal(["t.Svc"], session.Services);
        Assert.False(session.IsLoadingSchema);
        Assert.Equal("localhost", _invoker.Targets[0].Address.Host);
    }

    [Fact]
    public async Task Shows_errors_for_missing_files_and_unreachable_reflection()
    {
        var (_, session) = Create(Files());
        await session.LoadSchemaCommand.ExecuteAsync(null);
        Assert.Equal("Add a .proto file or use server reflection.", session.SchemaError);

        session.ProtoFiles.Add("missing.proto");
        await session.LoadSchemaCommand.ExecuteAsync(null);
        Assert.Contains("missing.proto", session.SchemaError);
        Assert.Null(session.Schema);

        session.Source = GrpcSchemaSource.Reflection;
        _invoker.StartError = new Yaapic.Core.Realtime.RealtimeConnectException("down");
        await session.LoadSchemaCommand.ExecuteAsync(null);
        Assert.NotEqual("", session.SchemaError);
        Assert.Empty(session.Services);
    }

    [Fact]
    public async Task Selects_the_saved_method_once_the_schema_is_loaded()
    {
        _protos.Add("a.proto", Proto);
        var (_, session) = Create(Files("a.proto") with { Method = "t.Svc/Upload" });
        Assert.Equal("t.Svc/Upload", session.MethodName);
        Assert.Null(session.SelectedMethod);

        await session.LoadSchemaCommand.ExecuteAsync(null);

        Assert.Equal("t.Svc", session.SelectedService);
        Assert.Equal("Upload", session.SelectedMethod?.Name);
    }

    [Fact]
    public async Task Keeps_an_unknown_saved_method_as_text()
    {
        _protos.Add("a.proto", Proto);
        var (_, session) = Create(Files("a.proto") with { Method = "x.Other/Nope" });

        await session.LoadSchemaCommand.ExecuteAsync(null);

        Assert.Null(session.SelectedMethod);
        Assert.Equal("x.Other/Nope", session.MethodName);
    }

    [Fact]
    public async Task Stores_paths_inside_the_workspace_relative_with_forward_slashes()
    {
        var root = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "ws"));
        var outside = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "other", "b.proto"));
        var (_, session) = Create(root: root);

        _dialogs.PickFileAnswer = Path.Combine(root, "protos", "a.proto");
        await session.AddProtoFileCommand.ExecuteAsync(null);
        _dialogs.PickFileAnswer = outside;
        await session.AddProtoFileCommand.ExecuteAsync(null);
        _dialogs.PickFolderAnswer = Path.Combine(root, "inc");
        await session.AddImportPathCommand.ExecuteAsync(null);

        Assert.Equal(["protos/a.proto", outside], session.ProtoFiles);
        Assert.Equal(["inc"], session.ImportPaths);
        session.RemoveProtoFileCommand.Execute("protos/a.proto");
        session.RemoveImportPathCommand.Execute("inc");
        Assert.Equal([outside], session.ProtoFiles);
        Assert.Empty(session.ImportPaths);
    }

    [Fact]
    public async Task Example_fills_the_message_and_asks_before_replacing_one()
    {
        _protos.Add("a.proto", Proto);
        var (_, session) = Create(Files("a.proto") with { Method = "t.Svc/Get" });
        await session.LoadSchemaCommand.ExecuteAsync(null);

        await session.ExampleCommand.ExecuteAsync(null);
        Assert.Contains("name", session.Message);
        Assert.Empty(_dialogs.ConfirmMessages);

        session.Message = "{}";
        _dialogs.ConfirmAnswer = false;
        await session.ExampleCommand.ExecuteAsync(null);
        Assert.Equal("{}", session.Message);
        _dialogs.ConfirmAnswer = true;
        await session.ExampleCommand.ExecuteAsync(null);
        Assert.Equal(2, _dialogs.ConfirmMessages.Count);
        Assert.Contains("name", session.Message);
    }

    [Fact]
    public void Example_needs_a_selected_method()
    {
        var (_, session) = Create();
        Assert.False(session.ExampleCommand.CanExecute(null));
    }

    [Fact]
    public void Options_round_trip_and_edits_raise_changed()
    {
        var options = new GrpcOptions(GrpcSchemaSource.Files, ["a.proto"], ["inc"], "t.Svc/Get", "{\"name\":\"x\"}");
        var (editor, session) = Create(options);
        Assert.Equal(options, session.ApplyTo(editor.ToDefinition()).Grpc);

        var raised = 0;
        session.Changed += (_, _) => raised++;
        session.Message = "{}";
        session.ProtoFiles.Add("b.proto");
        Assert.Equal(2, raised);
        session.Load(HttpRequestDefinition.Create("g", RequestProtocol.Grpc));
        Assert.Equal(GrpcOptions.Default, session.ApplyTo(editor.ToDefinition()).Grpc);
        Assert.Equal(2, raised);
    }

    [Fact]
    public async Task Changing_the_source_or_the_files_clears_the_schema()
    {
        _protos.Add("a.proto", Proto);
        var (_, session) = Create(Files("a.proto"));
        await session.LoadSchemaCommand.ExecuteAsync(null);
        Assert.NotNull(session.Schema);

        session.ProtoFiles.Add("b.proto");
        Assert.Null(session.Schema);
        Assert.Empty(session.Services);
        Assert.Equal("", session.SchemaStatus);

        session.ProtoFiles.Remove("b.proto");
        await session.LoadSchemaCommand.ExecuteAsync(null);
        Assert.NotNull(session.Schema);
        session.Source = GrpcSchemaSource.Reflection;
        Assert.Null(session.Schema);
    }

    [Fact]
    public void The_call_button_is_disabled_until_the_call_half_exists()
    {
        var (_, session) = Create();
        Assert.False(session.PrimaryCommand.CanExecute(null));
        Assert.Equal(GrpcSessionViewModel.Sources, new[] { GrpcSchemaSource.Reflection, GrpcSchemaSource.Files });
    }
}
