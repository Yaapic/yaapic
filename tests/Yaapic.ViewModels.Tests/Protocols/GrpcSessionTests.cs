using Yaapic.Core.Grpc.Calls;
using Yaapic.Core.Grpc.Json;
using Yaapic.Core.Grpc.Wire;
using Yaapic.Core.Http;
using Yaapic.Core.Realtime;
using Yaapic.Core.Variables;
using Yaapic.Domain.Environments;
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
    private readonly FakeVariableScopeProvider _scopes = new();

    private (RequestEditorViewModel Editor, GrpcSessionViewModel Session) Create(GrpcOptions? options = null, string root = "")
    {
        var services = new ProtocolServices(
            new FakeWebSocketConnector(), new FakeSseConnector(), new FakeMqttConnector(), _invoker, _protos,
            new FakeRequestAuthenticator(), TimeProvider.System, root);
        var editor = RequestEditorViewModel.FromDefinition(
            HttpRequestDefinition.Create("g", RequestProtocol.Grpc) with { Url = "http://localhost:5000", Grpc = options ?? GrpcOptions.Default },
            new RequestSender(new FakeHttpTransport((_, _) => throw new NotSupportedException())),
            _scopes,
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
    public void Sources_are_offered_and_the_call_button_reads_invoke()
    {
        var (_, session) = Create();
        Assert.True(session.PrimaryCommand.CanExecute(null));
        Assert.Equal("Invoke", session.PrimaryText);
        Assert.Equal(GrpcSessionViewModel.Sources, new[] { GrpcSchemaSource.Reflection, GrpcSchemaSource.Files });
    }

    private static async Task WaitAsync(Func<bool> condition)
    {
        for (var i = 0; i < 500 && !Holds(condition); i++)
        {
            await Task.Delay(10);
        }

        Assert.True(Holds(condition));
    }

    // Receivers append to Log.Rows off the test thread (no SynchronizationContext), so a read can race a mutation: treat it as not yet true.
    private static bool Holds(Func<bool> condition)
    {
        try
        {
            return condition();
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    private (RequestEditorViewModel Editor, GrpcSessionViewModel Session) Ready(string method, string message = "")
    {
        _protos.Add("a.proto", Proto);
        return Create(Files("a.proto") with { Method = method, Message = message });
    }

    private static byte[] Reply(GrpcSessionViewModel session, string method, string json) =>
        ProtoJsonEncoder.Encode(session.Schema!.Services.SelectMany(s => s.Methods).First(m => m.FullName == method).Output, json).Bytes!;

    [Fact]
    public async Task Unary_call_loads_the_schema_first_and_fills_the_result()
    {
        var (_, session) = Ready("t.Svc/Get", "{\"name\":\"x\"}");
        _invoker.Call.Responder = _ => Reply(session, "t.Svc/Get", "{\"n\":7}");
        _invoker.Call.Headers = [new KeyValueEntry("h", "1")];
        Assert.Null(session.Schema);

        await session.PrimaryCommand.ExecuteAsync(null);
        _invoker.Call.Finish(new GrpcStatus(0, ""), [new KeyValueEntry("t", "2")]);
        await WaitAsync(() => session.StatusText.Length > 0);

        Assert.NotNull(session.Schema);
        Assert.Contains("7", session.ResponseJson);
        Assert.Equal("OK (0)", session.StatusText);
        Assert.True(session.StatusIsOk);
        Assert.Equal(("h", "1"), (session.ResponseHeaders[0].Key, session.ResponseHeaders[0].Value));
        Assert.Equal("t", session.Trailers[0].Key);
        Assert.NotEqual("", session.TimeText);
        Assert.NotEqual("", session.SizeText);
        Assert.True(session.ShowsResponse);
        Assert.False(session.ShowsLog);
        Assert.False(session.IsActive);
        Assert.Equal("Invoke", session.PrimaryText);
        Assert.Contains(session.Log.Rows, r => r.Message.Text is { } t && t.Contains("OK"));
        Assert.Single(_invoker.Call.Written);
    }

    [Fact]
    public async Task Error_status_is_shown_and_a_new_invoke_clears_the_previous_result()
    {
        var (_, session) = Ready("t.Svc/Get", "{}");
        var first = new FakeGrpcCall();
        first.Finish(new GrpcStatus(5, "nope"));
        _invoker.NextCalls.Enqueue(first);

        await session.PrimaryCommand.ExecuteAsync(null);
        await WaitAsync(() => session.StatusText.Length > 0);

        Assert.Equal("NOT_FOUND (5)", session.StatusText);
        Assert.False(session.StatusIsOk);
        Assert.Equal("nope", session.StatusDetail);

        _invoker.Call.Finish(new GrpcStatus(0, ""));
        await session.PrimaryCommand.ExecuteAsync(null);
        await WaitAsync(() => session.StatusText == "OK (0)");
        Assert.Equal("", session.StatusDetail);
    }

    [Fact]
    public async Task A_schema_failure_stops_the_invoke_and_an_unknown_method_is_reported()
    {
        var (_, none) = Create(Files());
        await none.PrimaryCommand.ExecuteAsync(null);
        Assert.NotEqual("", none.SchemaError);
        Assert.Empty(_invoker.Targets);

        var (_, session) = Ready("x.Other/Nope");
        await session.PrimaryCommand.ExecuteAsync(null);
        Assert.Equal("Method x.Other/Nope was not found in the schema.", session.ComposerError);
        Assert.Empty(_invoker.Targets);
    }

    [Fact]
    public async Task Server_streaming_fills_the_log()
    {
        var (_, session) = Ready("t.Svc/Watch", "{}");
        await session.LoadSchemaCommand.ExecuteAsync(null);
        await session.PrimaryCommand.ExecuteAsync(null);
        Assert.True(session.IsActive);
        Assert.Equal("Cancel", session.PrimaryText);
        Assert.True(session.ShowsLog);
        Assert.False(session.ShowsResponse);

        _invoker.Call.Push(Reply(session, "t.Svc/Watch", "{\"n\":1}"));
        _invoker.Call.Push(Reply(session, "t.Svc/Watch", "{\"n\":2}"));
        _invoker.Call.Finish(new GrpcStatus(0, ""));
        await WaitAsync(() => !session.IsActive);

        Assert.Equal(2, session.Log.Rows.Count(r => r.Message.Direction == MessageDirection.Received));
        Assert.Equal("", session.ResponseJson);
        Assert.Equal("OK (0)", session.StatusText);
    }

    [Fact]
    public async Task Client_streaming_sends_messages_and_ends_the_stream()
    {
        var (_, session) = Ready("t.Svc/Upload");
        await session.LoadSchemaCommand.ExecuteAsync(null);
        Assert.False(session.SendCommand.CanExecute(null));

        await session.PrimaryCommand.ExecuteAsync(null);
        Assert.True(session.CanSend);
        session.Message = "{\"name\":\"a\"}";
        await session.SendCommand.ExecuteAsync(null);
        await session.EndStreamCommand.ExecuteAsync(null);
        Assert.Single(_invoker.Call.Written);
        Assert.True(_invoker.Call.RequestsCompleted);
        Assert.False(session.CanSend);

        _invoker.Call.Push(Reply(session, "t.Svc/Upload", "{\"n\":3}"));
        _invoker.Call.Finish(new GrpcStatus(0, ""));
        await WaitAsync(() => session.StatusText.Length > 0);
        Assert.Contains("3", session.ResponseJson);
        Assert.True(session.ShowsResponse);
    }

    [Fact]
    public async Task Bidi_echoes_and_cancel_ends_the_call_as_cancelled()
    {
        var (_, session) = Ready("t.Svc/Chat");
        await session.LoadSchemaCommand.ExecuteAsync(null);
        _invoker.Call.Responder = _ => Reply(session, "t.Svc/Chat", "{\"n\":9}");

        await session.PrimaryCommand.ExecuteAsync(null);
        session.Message = "{\"name\":\"a\"}";
        await session.SendCommand.ExecuteAsync(null);
        await WaitAsync(() => session.Log.Rows.Any(r => r.Message.Direction == MessageDirection.Received));
        Assert.True(session.ShowsLog);

        await session.PrimaryCommand.ExecuteAsync(null);
        await WaitAsync(() => !session.IsActive);
        Assert.Equal("CANCELLED (1)", session.StatusText);
    }

    [Fact]
    public async Task The_deadline_comes_from_the_request_timeout()
    {
        var (editor, session) = Ready("t.Svc/Get", "{}");
        _invoker.Call.Finish(new GrpcStatus(0, ""));
        editor.TimeoutSeconds = 5;
        await session.PrimaryCommand.ExecuteAsync(null);
        await WaitAsync(() => !session.IsActive);
        Assert.Equal(TimeSpan.FromSeconds(5), _invoker.Targets[0].Deadline);

        editor.TimeoutSeconds = 0;
        var second = new FakeGrpcCall();
        second.Finish(new GrpcStatus(0, ""));
        _invoker.NextCalls.Enqueue(second);
        await session.PrimaryCommand.ExecuteAsync(null);
        await WaitAsync(() => !session.IsActive);
        Assert.Null(_invoker.Targets[1].Deadline);
    }

    [Fact]
    public async Task An_encode_error_goes_to_the_composer_error()
    {
        var (_, session) = Ready("t.Svc/Get", "not json");

        await session.PrimaryCommand.ExecuteAsync(null);

        Assert.NotEqual("", session.ComposerError);
        Assert.False(session.IsActive);
        Assert.Empty(_invoker.Call.Written);
    }

    [Fact]
    public async Task Variables_are_resolved_in_the_message()
    {
        var (_, session) = Ready("t.Svc/Get", "{\"name\":\"{{who}}\"}");
        _scopes.Scopes = new VariableScopes(new EnvironmentDefinition(Guid.NewGuid(), "dev", [new KeyValueEntry("who", "bob")]), [], []);
        _invoker.Call.Finish(new GrpcStatus(0, ""));

        await session.PrimaryCommand.ExecuteAsync(null);
        await WaitAsync(() => !session.IsActive);

        Assert.True(_invoker.Call.Written[0].AsSpan().IndexOf("bob"u8) >= 0);
    }

    [Fact]
    public async Task The_protocol_picker_is_disabled_while_calling()
    {
        var (editor, session) = Ready("t.Svc/Watch", "{}");
        await session.LoadSchemaCommand.ExecuteAsync(null);
        Assert.True(editor.ProtocolPickerEnabled);

        await session.PrimaryCommand.ExecuteAsync(null);
        Assert.False(editor.ProtocolPickerEnabled);

        _invoker.Call.Finish(new GrpcStatus(0, ""));
        await WaitAsync(() => !session.IsActive);
        Assert.True(editor.ProtocolPickerEnabled);
    }
}
